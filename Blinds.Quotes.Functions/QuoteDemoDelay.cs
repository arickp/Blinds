using Microsoft.Extensions.Configuration;

namespace Blinds.Quotes.Functions;

/// <summary>Simulates processing latency without changing quote calculations.</summary>
public record QuoteDemoDelay(decimal MinimumSeconds, decimal MaximumSeconds)
{
    public static QuoteDemoDelay FromConfiguration(IConfiguration configuration)
    {
        var minimum = configuration.GetValue(Constants.QuoteDemoDelayMinSeconds, 5m);
        var maximum = configuration.GetValue(Constants.QuoteDemoDelayMaxSeconds, 10m);
        if (minimum < 0 || maximum < minimum)
            throw new InvalidOperationException(
                $"{Constants.QuoteDemoDelayMinSeconds} must be nonnegative and " +
                $"{Constants.QuoteDemoDelayMaxSeconds} must be greater than or equal to it.");

        return new QuoteDemoDelay(minimum, maximum);
    }

    public TimeSpan NextDelay()
    {
        if (MinimumSeconds == 0)
            return TimeSpan.Zero;

        var seconds = MinimumSeconds + (MaximumSeconds - MinimumSeconds) * (decimal)Random.Shared.NextDouble();
        return TimeSpan.FromSeconds((double)seconds);
    }
}
