using Blinds.Models;
using Blinds.Controllers;

namespace Blinds.Tests;

public class ApiUsageTests
{
    [Theory]
    [InlineData(7999, false, 0)]
    [InlineData(8000, true, 0)]
    [InlineData(10000, true, 0)]
    [InlineData(11500, true, 6)]
    public void WarningsAndCostsUseSeparateThresholds(long count, bool warning, decimal cost)
    {
        var budget = new ApiBudget { MonthlyAllowance = 10000, WarnPercent = 80, PricePerThousand = 4 };
        Assert.Equal(warning, budget.Warn(count));
        Assert.Equal(cost, budget.EstimatedUsd(count));
    }

    [Fact]
    public void NoPlanDoesNotImplyFreeUsage()
    {
        var budget = new ApiBudget();
        Assert.Null(budget.EstimatedUsd(500));
        Assert.False(budget.Warn(500));
    }

    [Fact]
    public void PeriodsSeparateServicesAndExcludeTheNextMonth()
    {
        var day = new DateOnly(2027, 1, 2);
        var report = new UsageReport(day, [], [
            new() { Day = day.AddDays(-2), Service = "Routes", Requests = 10 },
            new() { Day = day.AddDays(-1), Service = "Routes", Requests = 2 },
            new() { Day = day, Service = "Places", Requests = 30 },
            new() { Day = day, Service = "Routes", Requests = 4 },
            new() { Day = new DateOnly(2027, 2, 1), Service = "Routes", Requests = 20 }
        ]);
        Assert.Equal(6, report.Count("Routes", report.Month, report.Month.AddMonths(1)));
        Assert.Equal(4, report.Count("Routes", day, day.AddDays(1)));
        Assert.Equal(30, report.Count("Places", day, day.AddDays(1)));
    }
}
