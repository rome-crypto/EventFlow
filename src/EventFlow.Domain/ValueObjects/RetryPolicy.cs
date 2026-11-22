using EventFlow.Domain.Common;

namespace EventFlow.Domain.ValueObjects;

public sealed class RetryPolicy : ValueObject
{
    public int MaxAttempts { get; }

    public TimeSpan InitialDelay { get; }

    public TimeSpan MaxDelay { get; }

    public decimal BackoffMultiplier { get; }

    private RetryPolicy(
        int maxAttempts,
        TimeSpan initialDelay,
        TimeSpan maxDelay,
        decimal backoffMultiplier)
    {
        MaxAttempts = maxAttempts;
        InitialDelay = initialDelay;
        MaxDelay = maxDelay;
        BackoffMultiplier = backoffMultiplier;
    }

    public static RetryPolicy Create(
        int maxAttempts,
        TimeSpan initialDelay,
        TimeSpan maxDelay,
        decimal backoffMultiplier)
    {
        if (maxAttempts < 1)
            throw new ArgumentOutOfRangeException(
                nameof(maxAttempts),
                "Max attempts must be at least 1.");

        if (initialDelay <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(initialDelay),
                "Initial delay must be positive.");

        if (maxDelay < initialDelay)
            throw new ArgumentException(
                "Max delay cannot be less than initial delay.");

        if (backoffMultiplier < 1)
            throw new ArgumentOutOfRangeException(
                nameof(backoffMultiplier),
                "Backoff multiplier must be at least 1.");

        return new RetryPolicy(
            maxAttempts,
            initialDelay,
            maxDelay,
            backoffMultiplier);
    }

    public TimeSpan CalculateDelay(int retryNumber)
    {
        if (retryNumber < 1)
            throw new ArgumentOutOfRangeException(
                nameof(retryNumber),
                "Retry number must be at least 1.");

        var multiplier = (double)BackoffMultiplier;

        var calculatedTicks = InitialDelay.Ticks *
            Math.Pow(multiplier, retryNumber - 1);

        if (double.IsInfinity(calculatedTicks) ||
            calculatedTicks >= MaxDelay.Ticks)
        {
            return MaxDelay;
        }

        return TimeSpan.FromTicks(
            Math.Max(1, (long)calculatedTicks));
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return MaxAttempts;
        yield return InitialDelay;
        yield return MaxDelay;
        yield return BackoffMultiplier;
    }
}