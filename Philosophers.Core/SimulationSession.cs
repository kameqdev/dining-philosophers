using System.Diagnostics;

namespace Philosophers.Core;

public sealed class SimulationSession : IDisposable
{
    private readonly SimulationConfig _cfg;
    private readonly IArbitrationStrategy _strategy;
    private readonly Fork[] _forks;
    private readonly Philosopher[] _philosophers;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _lifecycleLock = new();

    private Thread? _watchdog;
    private ManualResetEventSlim? _startGate;
    private long _startTimestamp;
    private long _endTimestamp;
    private long _eatingSamplesSum;
    private long _sampleCount;
    private volatile bool _deadlockOccurred;
    private volatile bool _livelockOccurred;
    private volatile bool _isRunning;
    private bool _started;
    private bool _disposed;

    public SimulationSession(SimulationConfig cfg, IArbitrationStrategy strategy)
    {
        cfg.Validate();
        _cfg = cfg;
        _strategy = strategy;

        _forks = new Fork[cfg.PhilosopherCount];
        for (int i = 0; i < _forks.Length; i++)
            _forks[i] = new Fork();

        _philosophers = new Philosopher[cfg.PhilosopherCount];
        for (int i = 0; i < _philosophers.Length; i++)
        {
            var left = _forks[i];
            var right = _forks[(i + 1) % _forks.Length];
            _philosophers[i] = new Philosopher(i, left, right, strategy, cfg);
        }
    }

    public bool IsRunning => _isRunning;

    public void Start()
    {
        lock (_lifecycleLock)
        {
            if (_started)
                throw new InvalidOperationException("Simulation session has already been started.");

            _started = true;
            _isRunning = true;

            if (_cfg.SynchronizedStart)
                _startGate = new ManualResetEventSlim(false);

            foreach (var p in _philosophers)
                p.Start(_cts.Token, _startGate);

            if (_startGate is not null)
            {
                Thread.Sleep(25); // allow all OS threads to reach the start barrier
                _startTimestamp = Stopwatch.GetTimestamp();
                _startGate.Set();
            }
            else
            {
                _startTimestamp = Stopwatch.GetTimestamp();
            }

            _watchdog = new Thread(WatchdogLoop)
            {
                Name = "Watchdog",
                IsBackground = true,
            };
            _watchdog.Start();
        }
    }

    public SimulationSnapshot GetSnapshot()
    {
        var pSnapshots = new PhilosopherSnapshot[_philosophers.Length];
        long totalMeals = 0;
        int eatingNow = 0;
        long retries = 0;
        long preemptions = 0;

        for (int i = 0; i < _philosophers.Length; i++)
        {
            var p = _philosophers[i];
            var state = p.State;
            int meals = p.MealsEaten;

            pSnapshots[i] = new PhilosopherSnapshot(p.Id, state, meals, p.CurrentWaitMs);
            totalMeals += meals;
            if (state == PhilosopherState.Eating) eatingNow++;
            retries += p.LivelockRetries;
            preemptions += p.Preemptions;
        }

        retries = Math.Max(retries, _strategy.LiveRetries);

        var forkOwners = new int?[_forks.Length];
        for (int i = 0; i < _forks.Length; i++)
            forkOwners[i] = _forks[i].OwnerId;

        long endTs = Volatile.Read(ref _endTimestamp);
        double elapsed = _started
            ? Stopwatch.GetElapsedTime(_startTimestamp, endTs > 0 ? endTs : Stopwatch.GetTimestamp()).TotalSeconds
            : 0;

        return new SimulationSnapshot(
            _strategy.Name,
            pSnapshots,
            forkOwners,
            elapsed,
            _cfg.Speed.Multiplier,
            totalMeals,
            eatingNow,
            retries,
            preemptions,
            _deadlockOccurred,
            _livelockOccurred,
            _isRunning);
    }

    public SimulationResult Stop()
    {
        lock (_lifecycleLock)
        {
            if (_started)
            {
                _cts.Cancel();
                _watchdog?.Join();
                foreach (var p in _philosophers)
                    p.Join();

                Interlocked.CompareExchange(ref _endTimestamp, Stopwatch.GetTimestamp(), 0);
                _isRunning = false;
            }
        }

        long endTs = Volatile.Read(ref _endTimestamp);
        double elapsedSeconds = _started && endTs > 0
            ? Stopwatch.GetElapsedTime(_startTimestamp, endTs).TotalSeconds
            : 0;

        long totalMeals = _philosophers.Sum(p => (long)p.MealsEaten);
        long livelockRetries = _philosophers.Sum(p => p.LivelockRetries);
        long preemptions = _philosophers.Sum(p => p.Preemptions);
        long samples = Volatile.Read(ref _sampleCount);
        long eatingSum = Volatile.Read(ref _eatingSamplesSum);
        var (meanWait, p95Wait, p99Wait, maxWait) = MetricsCalculator.ComputeWaitStats(_philosophers);

        return new SimulationResult
        {
            StrategyName = _strategy.Name,
            PhilosopherCount = _cfg.PhilosopherCount,
            Profile = _cfg.Profile,
            ElapsedSeconds = elapsedSeconds,
            TotalMeals = totalMeals,
            Throughput = elapsedSeconds > 0 ? totalMeals / elapsedSeconds : 0,
            MeanWaitMs = meanWait,
            P95WaitMs = p95Wait,
            P99WaitMs = p99Wait,
            MaxWaitMs = maxWait,
            JainFairnessIndex = MetricsCalculator.ComputeJainFairness(_philosophers),
            AvgConcurrentEaters = samples > 0 ? (double)eatingSum / samples : 0,
            DeadlockOccurred = _deadlockOccurred,
            LivelockOccurred = _livelockOccurred,
            LivelockRetries = livelockRetries,
            Preemptions = preemptions,
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Stop();
        _startGate?.Dispose();
        _cts.Dispose();
        foreach (var f in _forks)
            f.Dispose();
    }

    private void WatchdogLoop()
    {
        long lastMeals = 0;
        long lastRetries = 0;
        long lastProgressTimestamp = _startTimestamp;

        while (!_cts.Token.IsCancellationRequested)
        {
            if (_cts.Token.WaitHandle.WaitOne(50))
                break;

            if (Stopwatch.GetElapsedTime(_startTimestamp) >= _cfg.Duration)
            {
                _cts.Cancel();
                break;
            }

            int eating = 0;
            int thinking = 0;
            long currentMeals = 0;
            long currentRetries = 0;
            for (int i = 0; i < _philosophers.Length; i++)
            {
                var state = _philosophers[i].State;
                if (state == PhilosopherState.Eating) eating++;
                else if (state == PhilosopherState.Thinking) thinking++;
                currentMeals += _philosophers[i].MealsEaten;
                currentRetries += _philosophers[i].LivelockRetries;
            }

            currentRetries = Math.Max(currentRetries, _strategy.LiveRetries);

            Interlocked.Add(ref _eatingSamplesSum, eating);
            Interlocked.Increment(ref _sampleCount);

            if (currentMeals > lastMeals || eating > 0)
            {
                lastMeals = currentMeals;
                lastRetries = currentRetries;
                lastProgressTimestamp = Stopwatch.GetTimestamp();
            }
            else if (thinking == 0)
            {
                double baseMs = _cfg.DeadlockThreshold.TotalMilliseconds;
                double effectiveMs = Math.Clamp(baseMs / Math.Sqrt(_cfg.Speed.Multiplier), baseMs, 4_000);
                if (Stopwatch.GetElapsedTime(lastProgressTimestamp).TotalMilliseconds >= effectiveMs)
                {
                    if (currentRetries > lastRetries)
                        _livelockOccurred = true;
                    else
                        _deadlockOccurred = true;

                    _cts.Cancel();
                    break;
                }
            }
        }

        Interlocked.CompareExchange(ref _endTimestamp, Stopwatch.GetTimestamp(), 0);
        _isRunning = false;
    }
}
