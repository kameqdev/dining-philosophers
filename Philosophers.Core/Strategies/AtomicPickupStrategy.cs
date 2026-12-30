namespace Philosophers.Core.Strategies;

public sealed class AtomicPickupStrategy : IArbitrationStrategy
{
    private readonly object _sync = new();

    public string Name => "AtomicPickup";

    public AcquisitionResult AcquireForks(
        int philosopherId,
        Fork leftFork,
        Fork rightFork,
        Action cleanFirstFork,
        CancellationToken ct)
    {
        using var reg = ct.Register(() =>
        {
            lock (_sync)
                Monitor.PulseAll(_sync);
        });

        bool acquired = false;

        lock (_sync)
        {
            while (!ct.IsCancellationRequested)
            {
                if (leftFork.TryAcquire(philosopherId))
                {
                    if (rightFork.TryAcquire(philosopherId))
                    {
                        acquired = true;
                        break;
                    }

                    leftFork.Release();
                }

                Monitor.Wait(_sync);
            }
        }

        if (!acquired)
            return new AcquisitionResult(false);

        try
        {
            cleanFirstFork();
            return new AcquisitionResult(true);
        }
        catch (OperationCanceledException)
        {
            ReleaseForks(philosopherId, leftFork, rightFork);
            return new AcquisitionResult(false);
        }
    }

    public void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork)
    {
        rightFork.Release();
        leftFork.Release();

        lock (_sync)
            Monitor.PulseAll(_sync);
    }

    public void Dispose() { }
}
