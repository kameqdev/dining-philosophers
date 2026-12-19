using Philosophers.Core;

namespace Philosophers.Core.Strategies;

public sealed class NaiveStrategy : IArbitrationStrategy
{
    public string Name => "Naive";

    public AcquisitionResult AcquireForks(int philosopherId, Fork leftFork, Fork rightFork, Action cleanFirstFork, CancellationToken ct)
    {
        bool hasLeft = false;
        try
        {
            leftFork.Acquire(philosopherId, ct);
            hasLeft = true;
            cleanFirstFork();
            rightFork.Acquire(philosopherId, ct);
            return new AcquisitionResult(true);
        } catch (OperationCanceledException)
        {
            if (hasLeft) leftFork.Release();
            return new AcquisitionResult(false);
        }
    }

    public void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork)
    {
        rightFork.Release();
        leftFork.Release();
    }

    public void Dispose() {}

}