namespace Philosophers.Core;

public sealed class Fork : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private int _ownerId = -1;
    public int? OwnerId { get {
            var id = Volatile.Read(ref _ownerId);
            return id >= 0 ? id : null;
        } 
    }

    public void Acquire(int philosopherId, CancellationToken ct)
    {
        _semaphore.Wait(ct);
        Volatile.Write(ref _ownerId, philosopherId);
    }

    public bool TryAcquire(int philosopherId, TimeSpan timeout, CancellationToken ct)
    {
        if (!_semaphore.Wait(timeout, ct)) return false;
        
        Volatile.Write(ref _ownerId, philosopherId);
        return true;
    }

    public bool TryAcquire(int philosopherId) => TryAcquire(philosopherId, TimeSpan.Zero, CancellationToken.None);

    public void Release()
    {
        Volatile.Write(ref _ownerId, -1);
        _semaphore.Release();
    }

    public void Dispose()
    {
        _semaphore.Dispose();
    }
}