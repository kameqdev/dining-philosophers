namespace Philosophers.Core;

public sealed class SimulationSpeed(double initialMultiplier = 1.0)
{
    public static SimulationSpeed RealTime { get; } = new(1.0);

    private double _multiplier = Validate(initialMultiplier);

    public double Multiplier
    {
        get => Volatile.Read(ref _multiplier);
        set => Volatile.Write(ref _multiplier, Validate(value));
    }

    public TimeSpan Scale(TimeSpan baseDuration)
    {
        if (baseDuration <= TimeSpan.Zero)
            return TimeSpan.Zero;

        double ms = baseDuration.TotalMilliseconds / Multiplier;
        return TimeSpan.FromMilliseconds(Math.Max(1.0, ms));
    }

    private static double Validate(double value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, 0);
        return value;
    }
}
