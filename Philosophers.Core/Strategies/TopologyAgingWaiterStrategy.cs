using System.Diagnostics;

namespace Philosophers.Core.Strategies;

public sealed class TopologyAgingWaiterStrategy(int philosopherCount, double agingWeightPerMs = 0.05)
    : IArbitrationStrategy
{
    private readonly object _sync = new();
    private readonly bool[] _forkInUse = new bool[philosopherCount];
    private readonly long[] _waitStartTimestamps = new long[philosopherCount];
    private readonly bool[] _granted = new bool[philosopherCount];

    public string Name => "TopologyAgingWaiter";

    public AcquisitionResult AcquireForks(
        int philosopherId,
        Fork leftFork,
        Fork rightFork,
        Action cleanFirstFork,
        CancellationToken ct)
    {
        using var reg = ct.Register(() =>
        {
            lock (_sync)
                Monitor.PulseAll(_sync);
        });

        bool acquired = false;

        lock (_sync)
        {
            _waitStartTimestamps[philosopherId] = Stopwatch.GetTimestamp();
            ScheduleLocked();

            while (!_granted[philosopherId] && !ct.IsCancellationRequested)
            {
                Monitor.Wait(_sync);
            }

            if (_granted[philosopherId])
            {
                _granted[philosopherId] = false;
                leftFork.TryAcquire(philosopherId);
                rightFork.TryAcquire(philosopherId);
                acquired = true;
            }
            else
            {
                _waitStartTimestamps[philosopherId] = 0;
            }
        }

        if (!acquired)
            return new AcquisitionResult(false);

        try
        {
            cleanFirstFork();
            return new AcquisitionResult(true);
        }
        catch (OperationCanceledException)
        {
            ReleaseForks(philosopherId, leftFork, rightFork);
            return new AcquisitionResult(false);
        }
    }

    public void ReleaseForks(int philosopherId, Fork leftFork, Fork rightFork)
    {
        rightFork.Release();
        leftFork.Release();

        lock (_sync)
        {
            _forkInUse[philosopherId] = false;
            _forkInUse[(philosopherId + 1) % philosopherCount] = false;
            ScheduleLocked();
        }
    }

    public void Dispose() { }

    /// <summary>
    /// Selects a maximum-weight independent set of waiting, non-conflicting philosophers
    /// on the ring, where weight = 1 + agingWeightPerMs * waitMs.
    /// </summary>
    private void ScheduleLocked()
    {
        long now = Stopwatch.GetTimestamp();
        double[] weights = new double[philosopherCount];
        bool anyEligible = false;

        for (int i = 0; i < philosopherCount; i++)
        {
            if (_waitStartTimestamps[i] > 0 && !_granted[i] &&
                !_forkInUse[i] && !_forkInUse[(i + 1) % philosopherCount])
            {
                double waitMs = Stopwatch.GetElapsedTime(_waitStartTimestamps[i], now).TotalMilliseconds;
                weights[i] = 1.0 + agingWeightPerMs * waitMs;
                anyEligible = true;
            }
        }

        if (!anyEligible)
            return;

        // Case A: exclude philosopher 0 -> solve path [1 .. N-1]
        var (scoreA, pickA) = SolvePath(weights, 1, philosopherCount - 1);

        // Case B: include philosopher 0 (if eligible) -> solve path [2 .. N-2]
        double scoreB = -1;
        bool[]? pickB = null;
        if (weights[0] > 0)
        {
            var (subScore, subPick) = SolvePath(weights, 2, philosopherCount - 2);
            scoreB = weights[0] + subScore;
            subPick[0] = true;
            pickB = subPick;
        }

        bool[] chosen = scoreB > scoreA && pickB is not null ? pickB : pickA;
        bool grantedAny = false;

        for (int i = 0; i < philosopherCount; i++)
        {
            if (!chosen[i] || weights[i] <= 0)
                continue;

            _forkInUse[i] = true;
            _forkInUse[(i + 1) % philosopherCount] = true;
            _waitStartTimestamps[i] = 0;
            _granted[i] = true;
            grantedAny = true;
        }

        if (grantedAny)
            Monitor.PulseAll(_sync);
    }

    private static (double Score, bool[] Picked) SolvePath(double[] weights, int start, int end)
    {
        bool[] picked = new bool[weights.Length];
        if (start > end)
            return (0, picked);

        int len = end - start + 1;
        double[] dp = new double[len + 1];
        bool[] take = new bool[len];

        for (int k = 0; k < len; k++)
        {
            double w = weights[start + k];
            double skip = dp[k];
            double include = w + (k >= 1 ? dp[k - 1] : 0);

            if (w > 0 && include > skip)
            {
                dp[k + 1] = include;
                take[k] = true;
            }
            else
            {
                dp[k + 1] = skip;
            }
        }

        for (int k = len - 1; k >= 0;)
        {
            if (take[k])
            {
                picked[start + k] = true;
                k -= 2;
            }
            else
            {
                k -= 1;
            }
        }

        return (dp[len], picked);
    }
}
