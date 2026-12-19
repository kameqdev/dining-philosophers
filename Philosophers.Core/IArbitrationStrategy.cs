namespace Philosophers.Core;

public interface IArbitrationStrategy : IDisposable
{
    string Name { get; }
    AcquisitionResult AcquireForks(int philosopherId, Fork leftFork, Fork rightFork, Action cleanFirstFork, CancellationToken ct);
    void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork);
}