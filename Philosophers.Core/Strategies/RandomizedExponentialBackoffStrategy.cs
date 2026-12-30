namespace Philosophers.Core.Strategies;

public sealed class RandomizedExponentialBackoffStrategy(double baseDelayMs = 2, double maxDelayMs = 64)
    : IArbitrationStrategy
{
    public string Name => "RandomizedExponentialBackoff";

    public AcquisitionResult AcquireForks(
        int philosopherId,
        Fork leftFork,
        Fork rightFork,
        Action cleanFirstFork,
        CancellationToken ct)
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

                if (rightFork.TryAcquire(philosopherId))
                    return new AcquisitionResult(true, LivelockRetries: retries);

                leftFork.Release();
                hasLeft = false;
                retries++;

                double cap = Math.Min(maxDelayMs, baseDelayMs * Math.Pow(2, Math.Min(retries, 10)));
                double delayMs = Random.Shared.NextDouble() * cap;
                if (ct.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(delayMs)))
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            if (hasLeft) leftFork.Release();
        }

        return new AcquisitionResult(false, LivelockRetries: retries);
    }

    public void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork)
    {
        rightFork.Release();
        leftFork.Release();
    }

    public void Dispose() { }
}
