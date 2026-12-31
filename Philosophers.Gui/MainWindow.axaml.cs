using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Philosophers.Core;

namespace Philosophers.Gui;

public partial class MainWindow : Window
{
    private readonly record struct SpeedOption(string Label, double Multiplier)
    {
        public override string ToString() => Label;
    }

    private static readonly SpeedOption[] SpeedOptions =
    [
        new("0.002x", 0.002),
        new("0.005x", 0.005),
        new("0.01x", 0.01),
        new("0.02x", 0.02),
        new("0.05x", 0.05),
        new("0.1x", 0.1),
        new("0.25x", 0.25),
        new("0.5x", 0.5),
        new("1x", 1.0),
        new("2x", 2.0),
    ];

    private readonly DispatcherTimer _timer;
    private readonly SimulationSpeed _speed = new(0.02);
    private SimulationSession? _session;
    private IArbitrationStrategy? _strategy;

    public MainWindow()
    {
        InitializeComponent();

        StrategyBox.ItemsSource = StrategyFactory.AvailableNames;
        StrategyBox.SelectedIndex = 0;

        CountBox.ItemsSource = new[] { 5, 10, 25, 50 };
        CountBox.SelectedIndex = 0;

        ProfileBox.ItemsSource = Enum.GetValues<WorkloadProfile>();
        ProfileBox.SelectedIndex = 1; // HighContention

        SpeedBox.ItemsSource = SpeedOptions;
        SpeedBox.SelectedIndex = 3; // 0.02x

        ApplyProfileDefaults(WorkloadProfile.HighContention);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += OnTimerTick;

        Closed += (_, _) => StopSession(showFinalSummary: false);
    }

    private void OnProfileChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ProfileBox.SelectedItem is WorkloadProfile profile)
            ApplyProfileDefaults(profile);
    }

    private void ApplyProfileDefaults(WorkloadProfile profile)
    {
        var (tMin, tMax, eMin, eMax) = profile switch
        {
            WorkloadProfile.Uniform => (10, 25, 10, 20),
            WorkloadProfile.HighContention => (1, 3, 15, 25),
            WorkloadProfile.Asymmetric => (1, 40, 5, 35),
            _ => (10, 25, 10, 20),
        };

        ThinkMinBox.Text = tMin.ToString(CultureInfo.InvariantCulture);
        ThinkMaxBox.Text = tMax.ToString(CultureInfo.InvariantCulture);
        CleanMinBox.Text = "1";
        CleanMaxBox.Text = "2";
        EatMinBox.Text = eMin.ToString(CultureInfo.InvariantCulture);
        EatMaxBox.Text = eMax.ToString(CultureInfo.InvariantCulture);
    }

    private void OnLivelockPresetClick(object? sender, RoutedEventArgs e)
    {
        // Staggered initial Think + constant Clean (150ms) >> fixed Backoff (5ms):
        // all threads share the exact same 155ms period while out of phase -> permanent livelock!
        StrategyBox.SelectedItem = "FixedBackoff";
        CountBox.SelectedItem = 5;
        ProfileBox.SelectedItem = WorkloadProfile.HighContention;
        SpeedBox.SelectedIndex = 8; // 1x

        ThinkMinBox.Text = "10";
        ThinkMaxBox.Text = "80";
        CleanMinBox.Text = "150";
        CleanMaxBox.Text = "150";
        EatMinBox.Text = "200";
        EatMaxBox.Text = "300";
        SyncStartBox.IsChecked = false;

        MetricsText.Text = "Livelock preset loaded (FixedBackoff, staggered Think 10-80ms, Clean=150ms, Speed=1x). Click Start — then try RandomizedExponentialBackoff!";
    }

    private void OnResetClick(object? sender, RoutedEventArgs e)
    {
        StrategyBox.SelectedIndex = 0; // Naive
        CountBox.SelectedIndex = 0; // 5
        ProfileBox.SelectedIndex = 1; // HighContention
        SpeedBox.SelectedIndex = 3; // 0.02x
        SyncStartBox.IsChecked = false;
        ApplyProfileDefaults(WorkloadProfile.HighContention);

        TableView.UpdateSnapshot(null);
        MetricsText.Text = "Ready.";
    }

    private void OnSpeedChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (SpeedBox.SelectedItem is SpeedOption opt)
            _speed.Multiplier = opt.Multiplier;
    }

    private void OnStartClick(object? sender, RoutedEventArgs e)
    {
        StopSession(showFinalSummary: false);

        string strategyName = StrategyBox.SelectedItem as string ?? StrategyFactory.AvailableNames[0];
        int n = CountBox.SelectedItem is int count ? count : 5;
        var profile = ProfileBox.SelectedItem is WorkloadProfile p ? p : WorkloadProfile.HighContention;

        if (SpeedBox.SelectedItem is SpeedOption opt)
            _speed.Multiplier = opt.Multiplier;

        int thinkMin = ParseNonNegativeInt(ThinkMinBox.Text, 1);
        int thinkMax = Math.Max(thinkMin, ParseNonNegativeInt(ThinkMaxBox.Text, thinkMin));
        int cleanMin = ParseNonNegativeInt(CleanMinBox.Text, 1);
        int cleanMax = Math.Max(cleanMin, ParseNonNegativeInt(CleanMaxBox.Text, cleanMin));
        int eatMin = ParseNonNegativeInt(EatMinBox.Text, 15);
        int eatMax = Math.Max(eatMin, ParseNonNegativeInt(EatMaxBox.Text, eatMin));

        // For Asymmetric without custom edits, keep profile's built-in per-philosopher asymmetry
        bool useCustomThinkEat = !(profile == WorkloadProfile.Asymmetric &&
                                   thinkMin == 1 && thinkMax == 40 && eatMin == 5 && eatMax == 35);

        var cfg = new SimulationConfig(n, TimeSpan.FromHours(1), profile)
        {
            Speed = _speed,
            CleaningMin = TimeSpan.FromMilliseconds(cleanMin),
            CleaningMax = TimeSpan.FromMilliseconds(cleanMax),
            ThinkMin = useCustomThinkEat ? TimeSpan.FromMilliseconds(thinkMin) : null,
            ThinkMax = useCustomThinkEat ? TimeSpan.FromMilliseconds(thinkMax) : null,
            EatMin = useCustomThinkEat ? TimeSpan.FromMilliseconds(eatMin) : null,
            EatMax = useCustomThinkEat ? TimeSpan.FromMilliseconds(eatMax) : null,
            SynchronizedStart = SyncStartBox.IsChecked == true,
        };

        _strategy = StrategyFactory.Create(strategyName, n, _speed);
        _session = new SimulationSession(cfg, _strategy);
        _session.Start();

        SetControlsRunning(true);
        _timer.Start();
    }

    private void OnStopClick(object? sender, RoutedEventArgs e)
    {
        StopSession(showFinalSummary: true);
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_session is null)
            return;

        var snap = _session.GetSnapshot();
        TableView.UpdateSnapshot(snap);

        double throughput = snap.ElapsedSeconds > 0 ? snap.TotalMeals / snap.ElapsedSeconds : 0;
        double maxCurrentWaitMs = 0;
        int starvingCount = 0;
        foreach (var p in snap.Philosophers)
        {
            if (p.CurrentWaitMs > maxCurrentWaitMs)
                maxCurrentWaitMs = p.CurrentWaitMs;
            if (p.CurrentWaitMs * snap.SpeedMultiplier >= TableCanvas.StarvationCriticalMs)
                starvingCount++;
        }

        MetricsText.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Time: {snap.ElapsedSeconds:F1}s | Meals: {snap.TotalMeals} | Throughput: {throughput:F1}/s | Eating: {snap.ConcurrentEaters} | Starving: {starvingCount} (max: {maxCurrentWaitMs:F0}ms) | Retries: {snap.LivelockRetries} | Preemptions: {snap.Preemptions} | Deadlock: {snap.DeadlockOccurred} | Livelock: {snap.LivelockOccurred}");

        if (!snap.IsRunning)
            StopSession(showFinalSummary: true);
    }

    private void StopSession(bool showFinalSummary)
    {
        _timer.Stop();

        if (_session is not null)
        {
            var finalSnap = _session.GetSnapshot();
            var result = _session.Stop();
            _session.Dispose();
            _session = null;

            _strategy?.Dispose();
            _strategy = null;

            TableView.UpdateSnapshot(finalSnap with { IsRunning = false });

            if (showFinalSummary)
            {
                MetricsText.Text = string.Create(
                    CultureInfo.InvariantCulture,
                    $"SUMMARY — Time: {result.ElapsedSeconds:F2}s | Meals: {result.TotalMeals} | Throughput: {result.Throughput:F1}/s | MeanWait: {result.MeanWaitMs:F1}ms | P99: {result.P99WaitMs:F1}ms | Jain: {result.JainFairnessIndex:F4} | Retries: {result.LivelockRetries} | Deadlock: {result.DeadlockOccurred} | Livelock: {result.LivelockOccurred}");
            }
        }

        SetControlsRunning(false);
    }

    private void SetControlsRunning(bool running)
    {
        StrategyBox.IsEnabled = !running;
        CountBox.IsEnabled = !running;
        ProfileBox.IsEnabled = !running;
        ThinkMinBox.IsEnabled = !running;
        ThinkMaxBox.IsEnabled = !running;
        CleanMinBox.IsEnabled = !running;
        CleanMaxBox.IsEnabled = !running;
        EatMinBox.IsEnabled = !running;
        EatMaxBox.IsEnabled = !running;
        SyncStartBox.IsEnabled = !running;
        LivelockPresetButton.IsEnabled = !running;
        ResetButton.IsEnabled = !running;
        StartButton.IsEnabled = !running;
        StopButton.IsEnabled = running;
    }

    private static int ParseNonNegativeInt(string? text, int fallback) =>
        int.TryParse(text, CultureInfo.InvariantCulture, out int v) && v >= 0 ? v : fallback;
}
