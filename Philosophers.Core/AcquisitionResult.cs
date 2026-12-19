namespace Philosophers.Core;

public readonly record struct AcquisitionResult(
    bool Acquired,
    int LivelockRetries = 0,
    int Preemptions = 0);