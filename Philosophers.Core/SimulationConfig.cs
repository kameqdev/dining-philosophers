namespace Philosophers.Core;

public sealed record SimulationConfig(int PhilosopherCount, TimeSpan Duration, WorkloadProfile Profile)
{
    public int Seed { get; init; } = 666;
    public TimeSpan CleaningMin { get; init; } = TimeSpan.FromMilliseconds(1);
    public TimeSpan CleaningMax { get; init; } = TimeSpan.FromMilliseconds(2);
    public TimeSpan DeadlockThreshold { get; init; } = TimeSpan.FromSeconds(2);

    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(PhilosopherCount, 2);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Duration, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(CleaningMin, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(CleaningMin, CleaningMax);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(DeadlockThreshold, TimeSpan.Zero);
    }
}