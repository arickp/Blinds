extern alias QuoteWorker;

using Microsoft.Extensions.Configuration;
using PDF = QuoteWorker::Blinds.Quotes.Functions.QuotePdf;
using WorkerModels = QuoteWorker::Blinds.Models;
using Delay = QuoteWorker::Blinds.Quotes.Functions.QuoteDemoDelay;

namespace Blinds.Tests;

public class QuoteCalculationTests
{
    [Fact]
    public void TotalRoundsEachBlindBeforeAddingLabor()
    {
        var start = new DateTimeOffset(2027, 1, 4, 11, 32, 0, TimeSpan.FromHours(-6));
        var installation = new WorkerModels.InstallationBooking("Test address",
            new WorkerModels.InstallationProposal(1, "Joe", start, start.AddHours(1), start.AddMinutes(-22), 22, 58m));
        var request = new WorkerModels.QuoteRequest(Guid.NewGuid().ToString("N"), "USD",
            [new("Kitchen", 1.05m, 1), new("Office", 1.05m, 1)], Installation: installation);

        Assert.Equal(58.22m, PDF.GetUsdTotal(request, 0.10m));
    }

    [Fact]
    public void ConversionAddsPercentageAndFlatFeeInUsdBeforeApplyingRate()
    {
        var (fee, converted) = PDF.ConvertTotal(100m, 2m, 1m, 0.90m);

        Assert.Equal(3m, fee);
        Assert.Equal(92.70m, converted);
    }

    [Fact]
    public void ConversionRoundsFeeAndConvertedTotalToCurrencyPrecision()
    {
        var (fee, converted) = PDF.ConvertTotal(10.50m, 1m, 0m, 0.5m);

        Assert.Equal(0.11m, fee);
        Assert.Equal(5.31m, converted);
    }

    [Theory]
    [InlineData("0", "10", 0)]
    [InlineData("0.01", "0.01", 10)]
    public void DemoDelaySupportsDisabledAndFractionalSeconds(
        string min, string max, int expectedMilliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), ConfigureDelay(min, max).NextDelay());
    }

    [Fact]
    public void ReversedBoundsFailConfiguration()
    {
        Assert.Throws<InvalidOperationException>(() => ConfigureDelay("0.02", "0.01"));
    }

    private static Delay ConfigureDelay(string min, string max) =>
        Delay.FromConfiguration(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [Constants.QuoteDemoDelayMinSeconds] = min,
                [Constants.QuoteDemoDelayMaxSeconds] = max
            }).Build());
}
