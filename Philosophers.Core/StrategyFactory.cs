using Philosophers.Core.Strategies;

namespace Philosophers.Core;

public static class StrategyFactory
{
    public static IReadOnlyList<string> AvailableNames { get; } =
    [
        "Naive",
        "AtomicPickup",
        "FixedBackoff",
        "SimpleWaiter",
        "RandomizedExponentialBackoff",
        "TopologyAgingWaiter",
        "WatchdogPreemption",
    ];

    public static IArbitrationStrategy Create(string name, int philosopherCount, SimulationSpeed? speed = null) => name switch
    {
        "Naive" => new NaiveStrategy(),
        "AtomicPickup" => new AtomicPickupStrategy(),
        "FixedBackoff" => new FixedBackoffStrategy(speed: speed),
        "SimpleWaiter" => new SimpleWaiterStrategy(philosopherCount),
        "RandomizedExponentialBackoff" => new RandomizedExponentialBackoffStrategy(speed: speed),
        "TopologyAgingWaiter" => new TopologyAgingWaiterStrategy(philosopherCount),
        "WatchdogPreemption" => new WatchdogPreemptionStrategy(speed: speed),
        _ => throw new ArgumentOutOfRangeException(nameof(name), $"Unknown strategy: {name}"),
    };
}
