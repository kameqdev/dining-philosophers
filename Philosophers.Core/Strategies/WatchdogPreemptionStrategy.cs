namespace Philosophers.Core.Strategies;

public sealed class WatchdogPreemptionStrategy(TimeSpan? waitTimeout = null, SimulationSpeed? speed = null)
    : IArbitrationStrategy
{
    private readonly TimeSpan _waitTimeout = waitTimeout ?? TimeSpan.FromMilliseconds(20);
    private readonly SimulationSpeed _speed = speed ?? SimulationSpeed.RealTime;

    public string Name => "WatchdogPreemption";

    public AcquisitionResult AcquireForks(
        int philosopherId,
        Fork leftFork,
        Fork rightFork,
        Action cleanFirstFork,
        CancellationToken ct)
    {
        int preemptions = 0;
        bool hasLeft = false;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                leftFork.Acquire(philosopherId, ct);
                hasLeft = true;
                cleanFirstFork();

                if (rightFork.TryAcquire(philosopherId, _speed.Scale(_waitTimeout), ct))
                    return new AcquisitionResult(true, Preemptions: preemptions);

                leftFork.Release();
                hasLeft = false;
                preemptions++;

                if (ct.WaitHandle.WaitOne(_speed.Scale(TimeSpan.FromMilliseconds(1))))
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            if (hasLeft) leftFork.Release();
        }

        return new AcquisitionResult(false, Preemptions: preemptions);
    }

    public void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork)
    {
        rightFork.Release();
        leftFork.Release();
    }

    public void Dispose() { }
}
