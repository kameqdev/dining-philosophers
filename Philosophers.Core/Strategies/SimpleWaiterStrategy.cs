using Philosophers.Core;

namespace Philosophers.Core.Strategies;

public sealed class SimpleWaiterStrategy(int philosopherCount, int? maxConcurrent = null) : IArbitrationStrategy
{
    private readonly SemaphoreSlim _waiter = new(
        maxConcurrent ?? philosopherCount - 1,
        maxConcurrent ?? philosopherCount - 1);
    public string Name => "SimpleWaiter";

    public AcquisitionResult AcquireForks(int philosopherId, Fork leftFork, Fork rightFork, Action cleanFirstFork, CancellationToken ct)
    {
        bool hasPermit = false;
        bool hasLeft = false;
        try
        {
            _waiter.Wait(ct);
            hasPermit = true;
            leftFork.Acquire(philosopherId, ct);
            hasLeft = true;
            cleanFirstFork();
            rightFork.Acquire(philosopherId, ct);
            return new AcquisitionResult(true);
        } catch (OperationCanceledException)
        {
            if (hasLeft) leftFork.Release();
            if (hasPermit) _waiter.Release();
            return new AcquisitionResult(false);
        }
    }

    public void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork)
    {
        leftFork.Release();
        rightFork.Release();
        _waiter.Release();
    }

    public void Dispose()
    {
        _waiter.Dispose();
    }
}