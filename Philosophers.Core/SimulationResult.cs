namespace Philosophers.Core;

public sealed record SimulationResult
{
    public required string StrategyName { get; init; }
    public required int PhilosopherCount { get; init; }
    public required WorkloadProfile Profile { get; init; }
    public required double ElapsedSeconds { get; init; }
    public required long TotalMeals { get; init; }
    public required double Throughput { get; init; }
    public required double MeanWaitMs { get; init; }
    public required double P95WaitMs { get; init; }
    public required double P99WaitMs { get; init; }
    public required double MaxWaitMs { get; init; }
    public required double JainFairnessIndex { get; init; }
    public required double AvgConcurrentEaters { get; init; }
    public required bool DeadlockOccurred { get; init; }
    public bool LivelockOccurred { get; init; }
    public required long LivelockRetries { get; init; }
    public required long Preemptions { get; init; }
    
}