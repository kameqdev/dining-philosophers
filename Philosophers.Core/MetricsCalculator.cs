namespace Philosophers.Core;

public static class MetricsCalculator
{
    public static (double Mean, double P95, double P99, double Max) ComputeWaitStats(Philosopher[] philosophers)
    {
        double[] allWaitTimes = [.. philosophers.SelectMany(p => p.WaitTimeMs)];
        if (allWaitTimes.Length == 0) return (0, 0, 0, 0);
        Array.Sort(allWaitTimes);
        return (
            allWaitTimes.Average(),
            Percentile(allWaitTimes, 0.95),
            Percentile(allWaitTimes, 0.99),
            allWaitTimes[^1]
        );
    }

    public static double ComputeJainFairness(Philosopher[] philosophers)
    {
        double sum = philosophers.Sum(p => (double)p.MealsEaten);
        double sumOfSquares = philosophers.Sum(p => (double)p.MealsEaten * p.MealsEaten);
        return sumOfSquares == 0 ? 0 : (sum * sum) / (philosophers.Length * sumOfSquares);
    }

    private static double Percentile(double[] sorted, double percentile)
    {
        int index = (int)Math.Ceiling(percentile * sorted.Length) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
    }
}