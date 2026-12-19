using System.Diagnostics;

namespace Philosophers.Core;

public sealed class Philosopher(int id, Fork leftFork, Fork rightFork, IArbitrationStrategy strategy, SimulationConfig cfg)
{
    private readonly Random _random = new(HashCode.Combine(cfg.Seed, id));
    private Thread? _thread;
    private volatile PhilosopherState _state = PhilosopherState.Thinking;
    private int _mealsEaten;
    private long _livelockRetries;
    private long _preemptions;
    private readonly List<double> _waitTimeMs = [];

    public int Id => id;
    public PhilosopherState State => _state;
    public int MealsEaten => Volatile.Read(ref _mealsEaten);
    public long LivelockRetries => Volatile.Read(ref _livelockRetries);
    public long Preemptions => Volatile.Read(ref _preemptions);
    public IReadOnlyList<double> WaitTimeMs => _waitTimeMs;

    public void Start(CancellationToken ct)
    {
        _thread = new Thread(() => RunLoop(ct))
        {
            Name = $"Philosopher-{id}",
            IsBackground = true,
        };
        _thread.Start();
    }

    public void Join() => _thread?.Join();

    private void RunLoop(CancellationToken ct)
    {
        var (thinkMin, thinkMax, eatMin, eatMax) = GetTimingProfile();

        while (!ct.IsCancellationRequested)
        {
            _state = PhilosopherState.Thinking;
            if (ct.WaitHandle.WaitOne(NextDelay(thinkMin, thinkMax))) break;

            _state = PhilosopherState.Hungry;
            long waitStart = Stopwatch.GetTimestamp();
            var result = strategy.AcquireForks(Id, leftFork, rightFork, () => CleanFirstFork(ct), ct);

            Interlocked.Add(ref _livelockRetries, result.LivelockRetries);
            Interlocked.Add(ref _preemptions, result.Preemptions);

            if (!result.Acquired) break;

            _waitTimeMs.Add(Stopwatch.GetElapsedTime(waitStart).TotalMilliseconds);

            try
            {
                _state = PhilosopherState.Eating;
                Thread.Sleep(NextDelay(eatMin, eatMax));
                Interlocked.Increment(ref _mealsEaten);
            } 
            finally
            {
                strategy.ReleaseForks(Id, leftFork, rightFork);
            }
        }
    }

    private TimeSpan NextDelay(int minMs, int maxMs) => 
        TimeSpan.FromMilliseconds(_random.Next(minMs, maxMs+1));

    private void CleanFirstFork(CancellationToken ct)
    {
        _state = PhilosopherState.CleaningFirst;
        int minMs = (int)cfg.CleaningMin.TotalMilliseconds;
        int maxMs = (int)cfg.CleaningMax.TotalMilliseconds;
        ct.WaitHandle.WaitOne(NextDelay(minMs, maxMs));
        ct.ThrowIfCancellationRequested();
        _state = PhilosopherState.Hungry;
    }

    private (int thinkMin, int thinkMax, int eatMin, int eatMax) GetTimingProfile() =>
        cfg.Profile switch
        {
            WorkloadProfile.Uniform => (10, 25, 10, 20),
            WorkloadProfile.HighContention => (1, 3, 15, 25),
            WorkloadProfile.Asymmetric => Id % 5 == 0 ? (1, 3, 20, 35) : (20, 40, 5, 10),
            _ => throw new ArgumentOutOfRangeException(),
        };
}