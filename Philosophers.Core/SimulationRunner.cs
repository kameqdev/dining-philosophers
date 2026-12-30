using System.Diagnostics;

namespace Philosophers.Core;

public static class SimulationRunner
{
    public static SimulationResult Run(SimulationConfig cfg, IArbitrationStrategy strat)
    {
        cfg.Validate();

        Fork[] forks = new Fork[cfg.PhilosopherCount];
        for (int i = 0; i < cfg.PhilosopherCount; i++)
            forks[i] = new Fork();

        using var cts = new CancellationTokenSource();

        try
        {
            Philosopher[] philosophers = new Philosopher[cfg.PhilosopherCount];
            for (int i = 0; i < cfg.PhilosopherCount; i++)
            {
                var lf = forks[i];
                var rf = forks[(i + 1) % cfg.PhilosopherCount];
                philosophers[i] = new Philosopher(i, lf, rf, strat, cfg);
            }

            long startTimestamp = Stopwatch.GetTimestamp();
            foreach (var p in philosophers)
                p.Start(cts.Token);

            bool deadlockOccurred = false;
            long eatingSamplesSum = 0;
            long sampleCount = 0;
            
            var watchdog = new Thread(() =>
            {
                long lastMeals = 0;
                long lastProgressTimestamp = startTimestamp;

                while (!cts.Token.IsCancellationRequested)
                {
                    if (cts.Token.WaitHandle.WaitOne(50)) break;

                    if (Stopwatch.GetElapsedTime(startTimestamp) >= cfg.Duration)
                    {
                        cts.Cancel();
                        break;
                    }

                    eatingSamplesSum += philosophers.Count(p => p.State == PhilosopherState.Eating);
                    sampleCount++;

                    long currentMeals = philosophers.Sum(p => (long)p.MealsEaten);
                    if (currentMeals > lastMeals)
                    {
                        lastMeals = currentMeals;
                        lastProgressTimestamp = Stopwatch.GetTimestamp();
                    } else if (Stopwatch.GetElapsedTime(lastProgressTimestamp) >= cfg.DeadlockThreshold)
                    {
                        deadlockOccurred = true;
                        cts.Cancel();
                        break;
                    }
                }
            })
            {
                Name = "Watchdog",
                IsBackground = true,
            };
            watchdog.Start();
            watchdog.Join();
            foreach (var p in philosophers) p.Join();

            var elapsedSeconds = Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds;
            var totalMeals = philosophers.Sum(p => (long)p.MealsEaten);
            var livelockRetries = philosophers.Sum(p => p.LivelockRetries);
            var preemptions = philosophers.Sum(p => p.Preemptions);
            var throughput = elapsedSeconds > 0 ? totalMeals / elapsedSeconds : 0;
            var avgConcurrentEaters = sampleCount > 0 ? (double)eatingSamplesSum / sampleCount : 0;
            var (meanWait, p95Wait, p99Wait, maxWait) = MetricsCalculator.ComputeWaitStats(philosophers);

            return new SimulationResult
            {
                StrategyName = strat.Name,
                PhilosopherCount = cfg.PhilosopherCount,
                Profile = cfg.Profile,
                ElapsedSeconds = elapsedSeconds,
                TotalMeals = totalMeals,
                Throughput = throughput,
                AvgConcurrentEaters = avgConcurrentEaters,
                DeadlockOccurred = deadlockOccurred,
                LivelockRetries = livelockRetries,
                Preemptions = preemptions,
                MeanWaitMs = meanWait,
                P95WaitMs = p95Wait,
                P99WaitMs = p99Wait,
                MaxWaitMs = maxWait,
                JainFairnessIndex = MetricsCalculator.ComputeJainFairness(philosophers),
                
            };
        }
        finally
        {
            foreach (var f in forks)
                f.Dispose();
        }



    }
}