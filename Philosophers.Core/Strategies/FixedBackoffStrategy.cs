namespace Philosophers.Core.Strategies;

public sealed class FixedBackoffStrategy(TimeSpan? backoff = null) : IArbitrationStrategy
{
    private readonly TimeSpan _backoff = backoff ?? TimeSpan.FromMilliseconds(5);
    public string Name => "FixedBackoff";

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

                if (ct.WaitHandle.WaitOne(_backoff)) break;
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