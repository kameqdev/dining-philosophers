namespace Philosophers.Core;

public interface IArbitrationStrategy : IDisposable
{
    string Name { get; }
    long LiveRetries => 0;
    AcquisitionResult AcquireForks(int philosopherId, Fork leftFork, Fork rightFork, Action cleanFirstFork, CancellationToken ct);
    void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork);
}