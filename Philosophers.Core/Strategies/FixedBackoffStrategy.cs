namespace Philosophers.Core.Strategies;

public sealed class FixedBackoffStrategy(TimeSpan? backoff = null, SimulationSpeed? speed = null) : IArbitrationStrategy
{
    private readonly TimeSpan _backoff = backoff ?? TimeSpan.FromMilliseconds(5);
    private readonly SimulationSpeed _speed = speed ?? SimulationSpeed.RealTime;
    private long _liveRetries;
    public string Name => "FixedBackoff";
    public long LiveRetries => Volatile.Read(ref _liveRetries);

    public AcquisitionResult AcquireForks(int philosopherId, Fork leftFork, Fork rightFork, Action cleanFirstFork, CancellationToken ct)
    {
        int retries = 0;
        bool hasLeft = false;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                leftFork.Acquire(philosopherId, ct);
                hasLeft = true;
                cleanFirstFork();

                if (rightFork.TryAcquire(philosopherId)) return new AcquisitionResult(true, LivelockRetries: retries);

                leftFork.Release();
                hasLeft = false;
                retries++;
                Interlocked.Increment(ref _liveRetries);

                if (ct.WaitHandle.WaitOne(_speed.Scale(_backoff))) break;
            }
        }
        catch (OperationCanceledException)
        {
            if (hasLeft) leftFork.Release();
        }

        return new AcquisitionResult(false, LivelockRetries: retries);
    }

    public void Dispose() {}

    public void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork)
    {
        leftFork.Release();
        rightFork.Release();
    }
}