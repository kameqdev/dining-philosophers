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
    private long _waitStartTimestamp;
    private readonly List<double> _waitTimeMs = [];

    public int Id => id;
    public PhilosopherState State => _state;
    public int MealsEaten => Volatile.Read(ref _mealsEaten);
    public long LivelockRetries => Volatile.Read(ref _livelockRetries);
    public long Preemptions => Volatile.Read(ref _preemptions);
    public IReadOnlyList<double> WaitTimeMs => _waitTimeMs;

    public double CurrentWaitMs
    {
        get
        {
            long start = Volatile.Read(ref _waitStartTimestamp);
            return start > 0 ? Stopwatch.GetElapsedTime(start).TotalMilliseconds : 0;
        }
    }

    public void Start(CancellationToken ct, ManualResetEventSlim? startGate = null)
    {
        _thread = new Thread(() => RunLoop(ct, startGate))
        {
            Name = $"Philosopher-{id}",
            IsBackground = true,
        };
        _thread.Start();
    }

    public void Join() => _thread?.Join();

    private void RunLoop(CancellationToken ct, ManualResetEventSlim? startGate)
    {
        if (startGate is not null)
        {
            try
            {
                startGate.Wait(ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        var (thinkMin, thinkMax, eatMin, eatMax) = GetTimingProfile();

        while (!ct.IsCancellationRequested)
        {
            _state = PhilosopherState.Thinking;
            var thinkDelay = NextDelay(thinkMin, thinkMax);
            if (thinkDelay > TimeSpan.Zero && ct.WaitHandle.WaitOne(thinkDelay)) break;

            _state = PhilosopherState.Hungry;
            long waitStart = Stopwatch.GetTimestamp();
            Volatile.Write(ref _waitStartTimestamp, waitStart);
            var result = strategy.AcquireForks(Id, leftFork, rightFork, () => CleanFirstFork(ct), ct);
            Volatile.Write(ref _waitStartTimestamp, 0);

            Interlocked.Add(ref _livelockRetries, result.LivelockRetries);
            Interlocked.Add(ref _preemptions, result.Preemptions);

            if (!result.Acquired) break;

            _waitTimeMs.Add(Stopwatch.GetElapsedTime(waitStart).TotalMilliseconds);

            try
            {
                _state = PhilosopherState.Eating;
                if (ct.WaitHandle.WaitOne(NextDelay(eatMin, eatMax))) break;
                Interlocked.Increment(ref _mealsEaten);
            } 
            finally
            {
                strategy.ReleaseForks(Id, leftFork, rightFork);
            }
        }
    }

    private TimeSpan NextDelay(int minMs, int maxMs)
    {
        if (maxMs <= 0) return TimeSpan.Zero;
        int ms = minMs == maxMs ? minMs : _random.Next(minMs, maxMs + 1);
        return ms <= 0 ? TimeSpan.Zero : cfg.Speed.Scale(TimeSpan.FromMilliseconds(ms));
    }

    private void CleanFirstFork(CancellationToken ct)
    {
        _state = PhilosopherState.CleaningFirst;
        int minMs = (int)cfg.CleaningMin.TotalMilliseconds;
        int maxMs = (int)cfg.CleaningMax.TotalMilliseconds;
        var delay = NextDelay(minMs, maxMs);
        if (delay > TimeSpan.Zero)
            ct.WaitHandle.WaitOne(delay);
        ct.ThrowIfCancellationRequested();
        _state = PhilosopherState.Hungry;
    }

    private (int thinkMin, int thinkMax, int eatMin, int eatMax) GetTimingProfile()
    {
        var (tMin, tMax, eMin, eMax) = cfg.Profile switch
        {
            WorkloadProfile.Uniform => (10, 25, 10, 20),
            WorkloadProfile.HighContention => (1, 3, 15, 25),
            WorkloadProfile.Asymmetric => Id % 5 == 0 ? (1, 3, 20, 35) : (20, 40, 5, 10),
            _ => throw new ArgumentOutOfRangeException(),
        };

        if (cfg.ThinkMin.HasValue && cfg.ThinkMax.HasValue)
        {
            tMin = (int)cfg.ThinkMin.Value.TotalMilliseconds;
            tMax = (int)cfg.ThinkMax.Value.TotalMilliseconds;
        }

        if (cfg.EatMin.HasValue && cfg.EatMax.HasValue)
        {
            eMin = (int)cfg.EatMin.Value.TotalMilliseconds;
            eMax = (int)cfg.EatMax.Value.TotalMilliseconds;
        }

        return (tMin, tMax, eMin, eMax);
    }
}