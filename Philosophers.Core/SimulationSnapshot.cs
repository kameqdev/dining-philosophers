namespace Philosophers.Core;

public readonly record struct PhilosopherSnapshot(
    int Id,
    PhilosopherState State,
    int MealsEaten,
    double CurrentWaitMs);

public sealed record SimulationSnapshot(
    string StrategyName,
    PhilosopherSnapshot[] Philosophers,
    int?[] ForkOwners,
    double ElapsedSeconds,
    double SpeedMultiplier,
    long TotalMeals,
    int ConcurrentEaters,
    long LivelockRetries,
    long Preemptions,
    bool DeadlockOccurred,
    bool LivelockOccurred,
    bool IsRunning);
