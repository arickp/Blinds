using System.Net;
using Blinds.Data;
using Blinds.Models;
using Blinds.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Blinds.Tests;

public class InstallationSchedulerTests
{
    private static readonly DateOnly Monday = new(2027, 1, 4);
    private static readonly TimeSpan ChicagoOffset = TimeSpan.FromHours(-6);

    [Theory]
    [InlineData("Previous job")]
    [InlineData("Another customer")]
    public async Task SchedulesFromPreviousAddressButBillsOnlyTheHqRoundTrip(string previous)
    {
        await using var db = await CreateDatabaseAsync();
        var joe = await AddSpecialistAsync(db, "Joe", 40m);
        var pricing = await db.InstallationSettings.SingleAsync();
        pricing.TravelEnabled = true;
        pricing.FuelPriceUsd = 3.50m;
        pricing.FuelEfficiency = 25;
        pricing.TravelFlatUsd = 5;
        pricing.TravelMarkupPercent = 25;
        AddAppointment(db, joe.Id, previous, 9, 30, 10, 0, 11, 0);
        await db.SaveChangesAsync();
        using var routes = new RecordedRoutes();
        using var http = new HttpClient(routes);

        var result = await CreateScheduler(db, http).FindAsync(Window(), 2, default);

        Assert.NotNull(result);
        Assert.Equal(At(11, 10), result.TravelStart);
        Assert.Equal(At(11, 32), result.Start);
        Assert.Equal(At(12, 32), result.End);
        Assert.Equal(58m, result.LaborTotalUsd);
        Assert.Equal(16093, result.TravelMeters);
        Assert.Equal(6.75m, result.TravelTotalUsd);
        Assert.Equal(3, routes.Requests.Count);
        Assert.Contains(previous, routes.Requests[1]);
        Assert.Contains("T17:10:00", routes.Requests[1]);
        Assert.Contains("Headquarters", routes.Requests[0]);
        Assert.Contains("Headquarters", routes.Requests[2]);
        Assert.DoesNotContain(previous, routes.Requests[0] + routes.Requests[2]);
    }

    [Fact]
    public async Task AJobCannotRunThroughLunch()
    {
        await using var db = await CreateDatabaseAsync();
        var joe = await AddSpecialistAsync(db, "Joe", 40m);
        AddAppointment(db, joe.Id, "Previous job", 9, 30, 10, 0, 11, 0);
        db.InstallationBreaks.Add(new InstallationBreak
        {
            InstallationSpecialistId = joe.Id, Start = new(12, 0), End = new(13, 0)
        });
        await db.SaveChangesAsync();
        using var http = new HttpClient(new RecordedRoutes());

        var result = await CreateScheduler(db, http).FindAsync(Window(), 2, default);

        Assert.NotNull(result);
        Assert.Equal(At(13, 0), result.Start);
    }

    [Fact]
    public async Task AutomaticallyPicksAnAvailableSpecialistAndHonorsAnExplicitPreference()
    {
        await using var db = await CreateDatabaseAsync();
        var joe = await AddSpecialistAsync(db, "Joe", 40m);
        var alex = await AddSpecialistAsync(db, "Alex", 60m);
        db.InstallationVacations.Add(new InstallationVacation
        {
            InstallationSpecialistId = joe.Id, FirstDay = Monday, LastDay = Monday
        });
        await db.SaveChangesAsync();
        using var http = new HttpClient(new RecordedRoutes());
        var scheduler = CreateScheduler(db, http);

        var auto = await scheduler.FindAsync(Window(), 2, default);
        var preferred = Window();
        preferred.SpecialistId = joe.Id;

        Assert.Equal(alex.Id, auto?.SpecialistId);
        Assert.Null(await scheduler.FindAsync(preferred, 2, default));
    }

    [Fact]
    public async Task RejectsAVisitIfItWouldMakeTheSpecialistLateForTheNextJob()
    {
        await using var db = await CreateDatabaseAsync();
        var joe = await AddSpecialistAsync(db, "Joe", 40m);
        AddAppointment(db, joe.Id, "Next job", 13, 20, 13, 30, 14, 0);
        await db.SaveChangesAsync();
        using var routes = new RecordedRoutes();
        using var http = new HttpClient(routes);
        var window = Window();
        window.Start = new(12, 0);
        window.End = new(13, 0);

        var result = await CreateScheduler(db, http).FindAsync(window, 2, default);

        Assert.Null(result);
        Assert.Contains(routes.Requests, request => request.Contains("Next job"));
    }

    [Fact]
    public async Task RejectsNonexistentChicagoTimeDuringSpringForward()
    {
        await using var db = await CreateDatabaseAsync();
        using var routes = new RecordedRoutes();
        using var http = new HttpClient(routes);
        var window = Window();
        window.Date = new DateOnly(2027, 3, 14);
        window.Start = new(2, 30);
        window.End = new(4, 0);

        await Assert.ThrowsAsync<InstallationUnavailableException>(
            () => CreateScheduler(db, http).FindAsync(window, 2, default));
        Assert.Empty(routes.Requests);
    }

    [Fact]
    public async Task UsesTheConfiguredZoneForTheSameLocalShift()
    {
        await using var db = await CreateDatabaseAsync();
        (await db.InstallationSettings.SingleAsync()).TimeZoneId = "America/New_York";
        await AddSpecialistAsync(db, "Joe", 40m);
        await db.SaveChangesAsync();
        using var http = new HttpClient(new RecordedRoutes());
        var proposal = await CreateScheduler(db, http).FindAsync(Window(), 2, default);
        Assert.NotNull(proposal);
        Assert.Equal(TimeSpan.FromHours(-5), proposal.Start.Offset);
        Assert.Equal("America/New_York", proposal.TimeZoneId);
    }

    [Theory]
    [InlineData(160934, true)]
    [InlineData(160934.4, true)]
    [InlineData(160935, false)]
    public void OneWayLimitIncludesExactlyOneHundredMiles(decimal meters, bool expected)
        => Assert.Equal(expected, InstallationScheduler.Serves(meters));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DistantHomeIsRejectedBeforeSchedulingEvenWithBillingOff(bool priceTravel)
    {
        await using var db = await CreateDatabaseAsync();
        using var routes = new RecordedRoutes(160935);
        using var http = new HttpClient(routes);
        var error = await Assert.ThrowsAsync<InstallationUnavailableException>(
            () => CreateScheduler(db, http).FindAsync(Window(), 1, default, priceTravel));
        Assert.Equal("Unfortunately, your area is not currently served by us.", error.Message);
        Assert.Contains("Headquarters", Assert.Single(routes.Requests));
    }

    private static InstallationInput Window() => new()
    {
        Date = Monday, Start = new(11, 0), End = new(16, 0), Address = "New job"
    };

    private static DateTimeOffset At(int hour, int minute) =>
        new(2027, 1, 4, hour, minute, 0, ChicagoOffset);

    private static InstallationScheduler CreateScheduler(BlindsDbContext db, HttpClient http)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [Constants.GoogleRoutesApiKey] = "test-only"
        }).Build();
        return new InstallationScheduler(db, new GoogleTravelTime(http, config), new FixedClock(At(8, 0)));
    }

    private static async Task<BlindsDbContext> CreateDatabaseAsync()
    {
        var db = new BlindsDbContext(new DbContextOptionsBuilder<BlindsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        var settings = await db.InstallationSettings.SingleAsync();
        settings.HeadquartersAddress = "Headquarters";
        settings.BreakMinutesBetweenCustomers = 10;
        settings.LaborMarkupFlatUsd = 10m;
        settings.LaborMarkupPercent = 20m;
        await db.SaveChangesAsync();
        return db;
    }

    private static async Task<InstallationSpecialist> AddSpecialistAsync(BlindsDbContext db, string name, decimal rate)
    {
        var specialist = new InstallationSpecialist
        {
            Name = name, HourlyRateUsd = rate,
            Shifts = [new() { Day = DayOfWeek.Monday, Start = new(9, 0), End = new(17, 0) }]
        };
        db.InstallationSpecialists.Add(specialist);
        await db.SaveChangesAsync();
        return specialist;
    }

    private static void AddAppointment(BlindsDbContext db, int id, string address,
        int travelHour, int travelMinute, int startHour, int startMinute, int endHour, int endMinute) =>
        db.InstallationAppointments.Add(new InstallationAppointment
        {
            Id = Guid.NewGuid(), InstallationSpecialistId = id, Address = address,
            BusyFrom = At(travelHour, travelMinute), Start = At(startHour, startMinute), End = At(endHour, endMinute)
        });

    private sealed class FixedClock(DateTimeOffset time) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => time.ToUniversalTime();
    }

    private sealed class RecordedRoutes(int outbound = 8000) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            // The actual scheduling route is deliberately unrelated to either billable leg.
            var meters = Requests.Last().Contains("TRAFFIC_AWARE") ? (Requests.Last().Contains("Another customer") ? 90000 : 4321) :
                Requests.Last().Contains("\"origin\":{\"address\":\"Headquarters\"}") ? outbound : 8093;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(
                    new { routes = new[] { new { duration = "1320s", distanceMeters = meters } } }))
            };
        }
    }
}
