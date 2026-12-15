using Blinds.Models;

namespace Blinds.Tests;

public class TravelPricingTests
{
    // Ten miles is 16,093.44 meters. Routes returns whole meters.
    [Theory]
    [InlineData(false, false, 3.50, 25, 16093, 0, 0, 1.40)]
    [InlineData(false, false, 3.50, 25, 16093, 5, 25, 6.75)]
    [InlineData(true, true, 1.50, 8, 100000, 0, 0, 12)]
    [InlineData(true, true, 1.50, 8, 25000, 4, 20, 7.60)]
    [InlineData(true, false, 1, 25, 16093, 0, 0, 1.51)]
    [InlineData(false, true, 3.50, 8, 100000, 0, 0, 7.40)]
    [InlineData(true, true, 1, 10, 10050, 0, 0, 1.01)]
    [InlineData(false, false, 4, 20, 0, 5, 100, 5)]
    public void ChargesOncePerTrip(bool liter, bool metric, decimal price, decimal efficiency,
        int meters, decimal flat, decimal percent, decimal expected)
    {
        var settings = new InstallationSettings {
            FuelPerLiter = liter, LitersPer100Km = metric, FuelPriceUsd = price,
            FuelEfficiency = efficiency, TravelEnabled = true,
            TravelFlatUsd = flat, TravelMarkupPercent = percent
        };
        Assert.Equal(expected, settings.TravelCharge(meters));
        settings.TravelEnabled = false;
        Assert.Equal(0m, settings.TravelCharge(meters));
    }

    [Theory]
    [InlineData(false, 25, 3.50, .14)]
    [InlineData(true, 8, 1.50, .19312128)]
    public void NormalizesToCostPerMile(bool metric, decimal efficiency, decimal price, decimal expected)
    {
        var settings = new InstallationSettings { FuelEfficiency = efficiency, FuelPriceUsd = price,
            FuelPerLiter = metric, LitersPer100Km = metric, TravelEnabled = true };
        Assert.Equal(expected, settings.FuelCostPerMile());
        settings.FuelEfficiency = 0;
        Assert.Throws<InvalidOperationException>(() => settings.TravelCharge(100));
    }
}
