namespace Philosophers.Core;

public sealed record SimulationConfig(int PhilosopherCount, TimeSpan Duration, WorkloadProfile Profile)
{
    public int Seed { get; init; } = 666;
    public TimeSpan CleaningMin { get; init; } = TimeSpan.FromMilliseconds(1);
    public TimeSpan CleaningMax { get; init; } = TimeSpan.FromMilliseconds(2);
    public TimeSpan DeadlockThreshold { get; init; } = TimeSpan.FromSeconds(2);
    public SimulationSpeed Speed { get; init; } = SimulationSpeed.RealTime;
    public TimeSpan? ThinkMin { get; init; }
    public TimeSpan? ThinkMax { get; init; }
    public TimeSpan? EatMin { get; init; }
    public TimeSpan? EatMax { get; init; }
    public bool SynchronizedStart { get; init; }

    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(PhilosopherCount, 2);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Duration, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(CleaningMin, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(CleaningMin, CleaningMax);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(DeadlockThreshold, TimeSpan.Zero);

        if (ThinkMin.HasValue && ThinkMax.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(ThinkMin.Value, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(ThinkMin.Value, ThinkMax.Value);
        }

        if (EatMin.HasValue && EatMax.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(EatMin.Value, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(EatMin.Value, EatMax.Value);
        }
    }
}