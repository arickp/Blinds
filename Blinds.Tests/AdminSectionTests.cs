using Blinds.Controllers;
using Blinds.Data;
using Blinds.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Blinds.Tests;

public class AdminSectionTests
{
    [Theory]
    [InlineData("Business")]
    [InlineData("Employees")]
    [InlineData("Transportation")]
    public async Task EachFormOwnsOnlyItsSettings(string page)
    {
        await using var db = new BlindsDbContext(new DbContextOptionsBuilder<BlindsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        var controller = new AdminInstallationsController(db, new ConfigurationBuilder().Build())
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), new MemoryTemp())
        };
        Assert.Equal("Business", Assert.IsType<RedirectToActionResult>(controller.Index()).ActionName);
        var input = new InstallationSettings
        {
            TimeZoneId = "America/New_York", HeadquartersAddress = "Main Street",
            LaborMarkupPercent = 20, LaborMarkupFlatUsd = 8, BreakMinutesBetweenCustomers = 15,
            TravelEnabled = true, FuelPriceUsd = 3, FuelEfficiency = 25, TravelFlatUsd = 5
        };
        var result = page switch {
            "Business" => await controller.SaveBusiness(input, default),
            "Employees" => await controller.SaveLabor(input, default),
            _ => await controller.SaveTransportation(input, default)
        };
        Assert.Equal(page, Assert.IsType<RedirectToActionResult>(result).ActionName);
        var saved = await db.InstallationSettings.AsNoTracking().SingleAsync();
        Assert.Equal(page == "Business" ? "America/New_York" : "America/Chicago", saved.TimeZoneId);
        Assert.Equal(page == "Business" ? "Main Street" : null, saved.HeadquartersAddress);
        Assert.Equal(page == "Employees" ? 15 : 0, saved.BreakMinutesBetweenCustomers);
        Assert.Equal(page == "Employees" ? 20m : 0m, saved.LaborMarkupPercent);
        Assert.Equal(page == "Employees" ? 8m : 0m, saved.LaborMarkupFlatUsd);
        Assert.Equal(page == "Transportation", saved.TravelEnabled);
        Assert.Equal(page == "Transportation" ? 5m : 0m, saved.TravelFlatUsd);
    }

    [Theory]
    [InlineData(true, 7)]
    [InlineData(false, 7)]
    [InlineData(true, 3)]
    [InlineData(false, 3)]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    public async Task SelectedWeekdaysAreSavedOnce(bool isBreak, int count)
    {
        await using var db = new BlindsDbContext(new DbContextOptionsBuilder<BlindsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.InstallationSpecialists.Add(new InstallationSpecialist { Id = 1, Name = "Test" });
        await db.SaveChangesAsync();
        var admin = new AdminInstallationsController(db, new ConfigurationBuilder().Build())
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), new MemoryTemp())
        };
        var days = Enum.GetValues<DayOfWeek>().Take(count).ToArray();
        for (var i = 0; i < 2; i++)
            await admin.Hours(1, days, new TimeOnly(9, 0), new TimeOnly(10, 0), isBreak, default);
        Assert.Equal(count == 0, admin.TempData.ContainsKey("InstallationError"));
        Assert.Equal(days, isBreak
            ? db.InstallationBreaks.Select(x => x.Day!.Value).OrderBy(d => d).ToArray()
            : db.InstallationShifts.Select(x => x.Day).OrderBy(d => d).ToArray());
    }

    private class MemoryTemp : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
