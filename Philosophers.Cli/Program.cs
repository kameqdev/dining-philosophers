using System.Globalization;
using Philosophers.Core;
using Philosophers.Core.Strategies;

double durationSeconds = 5;
int runsPerConfig = 3;
int baseSeed = 42;
string outputPath = "benchmark_results.csv";

for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--duration" && i + 1 < args.Length &&
        double.TryParse(args[i + 1], CultureInfo.InvariantCulture, out double parsedDuration) &&
        parsedDuration > 0)
    {
        durationSeconds = parsedDuration;
        i++;
    }
    else if (args[i] == "--runs" && i + 1 < args.Length &&
        int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out int parsedRuns) &&
        parsedRuns > 0)
    {
        runsPerConfig = parsedRuns;
        i++;
    }
    else if (args[i] == "--output" && i + 1 < args.Length)
    {
        outputPath = args[i + 1];
        i++;
    }
}

int[] philosopherCounts = [5, 10, 25, 50];
WorkloadProfile[] profiles = [WorkloadProfile.Uniform, WorkloadProfile.HighContention, WorkloadProfile.Asymmetric];

Func<int, IArbitrationStrategy>[] strategyFactories =
[
    _ => new NaiveStrategy(),
    _ => new AtomicPickupStrategy(),
    _ => new FixedBackoffStrategy(),
    n => new SimpleWaiterStrategy(n),
    _ => new RandomizedExponentialBackoffStrategy(),
    n => new TopologyAgingWaiterStrategy(n),
    _ => new WatchdogPreemptionStrategy(),
];

int totalRuns = philosopherCounts.Length * profiles.Length * strategyFactories.Length * runsPerConfig;
int currentRun = 0;

using var writer = new StreamWriter(outputPath);
writer.WriteLine(
    "Strategy,N,Profile,Run,Seed,ElapsedSeconds,TotalMeals,Throughput,MeanWaitMs,P95WaitMs,P99WaitMs,MaxWaitMs,JainFairnessIndex,AvgConcurrentEaters,DeadlockOccurred,LivelockRetries,Preemptions");
writer.Flush();

Console.WriteLine($"Running {totalRuns} benchmarks (duration={durationSeconds}s, runs={runsPerConfig}) -> {outputPath}");

foreach (int n in philosopherCounts)
{
    foreach (var profile in profiles)
    {
        foreach (var createStrategy in strategyFactories)
        {
            for (int run = 1; run <= runsPerConfig; run++)
            {
                currentRun++;
                int seed = baseSeed + run - 1;
                var cfg = new SimulationConfig(n, TimeSpan.FromSeconds(durationSeconds), profile) { Seed = seed };
                using var strategy = createStrategy(n);

                Console.Write($"[{currentRun}/{totalRuns}] {strategy.Name,-28} N={n,-2} {profile,-14} run {run}/{runsPerConfig} ... ");
                var r = SimulationRunner.Run(cfg, strategy);

                string csvRow = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{r.StrategyName},{r.PhilosopherCount},{r.Profile},{run},{seed},{r.ElapsedSeconds:F3},{r.TotalMeals},{r.Throughput:F2},{r.MeanWaitMs:F3},{r.P95WaitMs:F3},{r.P99WaitMs:F3},{r.MaxWaitMs:F3},{r.JainFairnessIndex:F4},{r.AvgConcurrentEaters:F3},{r.DeadlockOccurred},{r.LivelockRetries},{r.Preemptions}");

                writer.WriteLine(csvRow);
                writer.Flush();

                Console.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Throughput={r.Throughput,6:F1}/s  P99={r.P99WaitMs,6:F1}ms  Jain={r.JainFairnessIndex:F3}  Deadlock={r.DeadlockOccurred}"));
            }
        }
    }
}

Console.WriteLine($"\nDone! Results saved to {Path.GetFullPath(outputPath)}");
