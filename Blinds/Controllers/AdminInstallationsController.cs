using Blinds.Data;
using Blinds.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Blinds.Controllers;

/// <summary>Maintains weekly wall-clock rules separately from booked instants.</summary>
[Route("admin/installations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminInstallationsController(BlindsDbContext db, IConfiguration config) : AdminController(db, config)
{
    [HttpGet]
    public IActionResult Index() => RedirectToAction(nameof(Business));

    [HttpGet("/admin/business")]
    public async Task<IActionResult> Business(CancellationToken cancellationToken)
    {
        ViewData["Payments"] = Payments.CheckoutGateway.Configured(SettingsConfig);
        ViewData["Webhook"] = SettingsConfig[Constants.SigningSecret]?.StartsWith("whsec_") == true;
        ViewData["Routes"] = !string.IsNullOrWhiteSpace(SettingsConfig[Constants.GoogleRoutesApiKey]);
        return View(await Db.InstallationSettings.AsNoTracking().SingleAsync(cancellationToken));
    }

    [HttpGet("/admin/transportation")]
    public async Task<IActionResult> Transportation(CancellationToken cancellationToken) =>
        View(await Db.InstallationSettings.AsNoTracking().SingleAsync(cancellationToken));

    [HttpGet("/admin/employees")]
    public async Task<IActionResult> Employees(CancellationToken cancellationToken)
    {
        var settings = await Db.InstallationSettings.AsNoTracking().SingleAsync(cancellationToken);
        var specialists = await Db.InstallationSpecialists.AsNoTracking().AsSplitQuery()
            .Include(specialist => specialist.Shifts).Include(specialist => specialist.Breaks)
            .Include(specialist => specialist.Vacations).OrderBy(specialist => specialist.Name)
            .ToListAsync(cancellationToken);
        return View(new InstallationAdminPage(settings, specialists));
    }

    [HttpGet("/admin/bookings")]
    public async Task<IActionResult> Bookings(CancellationToken cancellationToken,
        string status = "All", int pageNumber = 1)
    {
        var report = await BookingsPage.LoadAsync(Db, DateTimeOffset.UtcNow, status, pageNumber, cancellationToken);
        return View(report);
    }

    [HttpPost("/admin/bookings/{id:guid}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBooking(Guid id, string expectedStatus, string status,
        int pageNumber, CancellationToken ct)
    {
        // Lock in the same order as Checkout and payment reconciliation. A stale form
        // must never delete a newly confirmed appointment on the strength of a proposal.
        await using var tx = await Db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var quote = await Db.QuoteDocuments.FromSqlInterpolated(
            $"SELECT * FROM [QuoteDocuments] WITH (UPDLOCK) WHERE Id = {id}").SingleOrDefaultAsync(ct);
        var slot = await Db.InstallationAppointments.SingleOrDefaultAsync(a => a.Id == id, ct);
        var now = DateTimeOffset.UtcNow;
        if (!BookingsPage.CanDelete(quote, slot, expectedStatus, now))
        {
            TempData["BookingError"] = "Booking changed, unavailable or awaiting payment. Refresh and check its status.";
        }
        else
        {
            if (quote != null) quote.BookingDeletedAt = now;
            if (slot != null) Db.Remove(slot);
            await Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            TempData["BookingMessage"] = "Booking deleted. No refund was issued.";
        }
        return RedirectToAction(nameof(Bookings), new { status, pageNumber });
    }

    // Open the original stored PDF inline. The regular customer download stays unchanged.
    [HttpGet("/admin/bookings/{id:guid}/pdf")]
    public async Task<IActionResult> BookingPdf(Guid id, CancellationToken ct)
    {
        var pdf = await Db.QuoteDocuments.Where(q => q.Id == id)
            .Select(q => q.Pdf).SingleOrDefaultAsync(ct);
        return pdf == null ? NotFound() : File(pdf, "application/pdf");
    }

    // Keep network probes off the normal page load. A Routes request can incur a charge.
    [HttpPost("check-integrations")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIntegrations([FromServices] Scheduling.GoogleTravelTime routes,
        CancellationToken ct)
    {
        var results = new List<string>();
        var key = SettingsConfig[Constants.StripeKey];
        if (key?.StartsWith("sk_test_") == true || key?.StartsWith("rk_test_") == true)
        {
            var client = new Stripe.StripeClient(key);
            try
            {
                var catalog = await Db.Set<CatalogItem>().Select(x => x.ProductId).ToListAsync(ct);
                var products = await new Stripe.ProductService(client).ListAsync(
                    new() { Ids = catalog, Active = true, Limit = 100 }, cancellationToken: ct);
                results.Add($"Stripe sandbox products available: {products.Data.Count}/{catalog.Count}.");
            }
            catch (Stripe.StripeException) { results.Add("Stripe product check failed. Check key permissions."); }
            try
            {
                var tax = await new Stripe.Tax.SettingsService(client).GetAsync(cancellationToken: ct);
                results.Add($"Stripe Tax settings: {tax.Status}.");
            }
            catch (Stripe.StripeException) { results.Add("Cannot read Stripe Tax settings."); }
        }
        else results.Add("Sandbox key missing.");
        try
        {
            await routes.EstimateAsync("Houston City Hall, Houston TX", "Discovery Green, Houston TX",
                DateTimeOffset.UtcNow.AddHours(1), ct);
            results.Add("Google Routes returned a driving time.");
        }
        catch (Exception e) when (!ct.IsCancellationRequested &&
            e is Scheduling.InstallationUnavailableException or HttpRequestException or TaskCanceledException)
        { results.Add("Google Routes unavailable."); }
        results.Add(await Db.Set<ProcessedPayment>().AnyAsync(ct)
            ? "A verified payment event has been processed." : "No payment event processed yet.");
        TempData["Checks"] = string.Join(" ", results);
        return RedirectToAction(nameof(Business));
    }

    // Each tab writes only the columns it owns, even when two tabs are open at once.
    [HttpPost("/admin/business")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBusiness([Bind("TimeZoneId,HeadquartersAddress")] InstallationSettings input,
        CancellationToken ct)
    {
        if (!ModelState.IsValid || !TimeZoneInfo.TryFindSystemTimeZoneById(input.TimeZoneId, out _))
            return InvalidInput("Check the scheduling time zone and headquarters address.", nameof(Business));
        var settings = await Db.InstallationSettings.SingleAsync(ct);
        settings.TimeZoneId = input.TimeZoneId;
        settings.HeadquartersAddress = input.HeadquartersAddress?.Trim();
        return await SaveSection(nameof(Business), ct);
    }

    [HttpPost("/admin/employees/settings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLabor(
        [Bind("BreakMinutesBetweenCustomers,LaborMarkupFlatUsd,LaborMarkupPercent")] InstallationSettings input,
        CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return InvalidInput("Check the break duration and labor markups.");
        var settings = await Db.InstallationSettings.SingleAsync(ct);
        settings.BreakMinutesBetweenCustomers = input.BreakMinutesBetweenCustomers;
        settings.LaborMarkupFlatUsd = input.LaborMarkupFlatUsd;
        settings.LaborMarkupPercent = input.LaborMarkupPercent;
        return await SaveSection(nameof(Employees), ct);
    }

    [HttpPost("/admin/transportation")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTransportation(
        [Bind("TravelEnabled,FuelPerLiter,LitersPer100Km,FuelPriceUsd,FuelEfficiency,TravelFlatUsd,TravelMarkupPercent")]
        InstallationSettings input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return InvalidInput("Check fuel, efficiency and travel markup values.", nameof(Transportation));
        if (input.TravelEnabled && (input.FuelPriceUsd < .0001m || input.FuelEfficiency < .0001m))
            return InvalidInput("Travel billing requires a positive fuel price and vehicle efficiency.", nameof(Transportation));
        if (decimal.Round(input.FuelPriceUsd, 4) != input.FuelPriceUsd ||
            decimal.Round(input.FuelEfficiency, 4) != input.FuelEfficiency ||
            decimal.Round(input.TravelMarkupPercent, 4) != input.TravelMarkupPercent ||
            decimal.Round(input.TravelFlatUsd, 2) != input.TravelFlatUsd)
            return InvalidInput("Use up to four decimal places, or two for the flat fee.", nameof(Transportation));

        var settings = await Db.InstallationSettings.SingleAsync(cancellationToken);
        settings.TravelEnabled = input.TravelEnabled;
        settings.FuelPerLiter = input.FuelPerLiter;
        settings.LitersPer100Km = input.LitersPer100Km;
        settings.FuelPriceUsd = input.FuelPriceUsd;
        settings.FuelEfficiency = input.FuelEfficiency;
        settings.TravelFlatUsd = input.TravelFlatUsd;
        settings.TravelMarkupPercent = input.TravelMarkupPercent;
        return await SaveSection(nameof(Transportation), cancellationToken);
    }

    private async Task<IActionResult> SaveSection(string destination, CancellationToken ct)
    {
        await Db.SaveChangesAsync(ct);
        TempData["SectionSaved"] = "Settings saved.";
        return RedirectToAction(destination);
    }

    [HttpPost("specialists")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Specialist(int? specialistId, string? name, decimal? hourlyRate,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(name) || name.Length > 100 ||
            hourlyRate is null or < 0.01m or > 10000m)
            return InvalidInput("Enter an employee name and a positive hourly rate.");

        InstallationSpecialist specialist;
        if (specialistId.HasValue)
        {
            var saved = await Db.InstallationSpecialists.FindAsync([specialistId.Value], cancellationToken);
            if (saved is null)
                return NotFound();
            specialist = saved;
        }
        else
        {
            specialist = new InstallationSpecialist();
            Db.InstallationSpecialists.Add(specialist);
        }

        specialist.Name = name.Trim();
        specialist.HourlyRateUsd = hourlyRate.Value;
        await Db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Employees));
    }

    [HttpPost("{specialistId:int}/hours")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Hours(int specialistId, DayOfWeek[] days, TimeOnly? start, TimeOnly? end,
        bool dailyBreak, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || days is not { Length: > 0 } || days.Any(d => !Enum.IsDefined(d)) ||
            start is null || end is null || start >= end)
            return InvalidInput("Select at least one day and enter a start time before the end time.");

        if (!await Db.InstallationSpecialists.AnyAsync(s => s.Id == specialistId, cancellationToken))
            return NotFound();

        // Save the selected days together. A legacy break with no day already covers the entire week.
        var selected = days.Distinct();
        if (dailyBreak)
        {
            var existing = await Db.InstallationBreaks.Where(b => b.InstallationSpecialistId == specialistId &&
                b.Start == start.Value && b.End == end.Value).Select(b => b.Day).ToListAsync(cancellationToken);
            if (!existing.Contains(null))
                foreach (var day in selected.Where(d => !existing.Contains(d)))
                    Db.InstallationBreaks.Add(new InstallationBreak
                    {
                        InstallationSpecialistId = specialistId, Day = day, Start = start.Value, End = end.Value
                    });
        }
        else
        {
            var existing = await Db.InstallationShifts.Where(s => s.InstallationSpecialistId == specialistId &&
                s.Start == start.Value && s.End == end.Value).Select(s => s.Day).ToListAsync(cancellationToken);
            foreach (var day in selected.Except(existing))
                Db.InstallationShifts.Add(new InstallationShift
                {
                    InstallationSpecialistId = specialistId, Day = day, Start = start.Value, End = end.Value
                });
        }

        TempData["OpenEmployee"] = specialistId;
        await Db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Employees));
    }

    [HttpPost("{specialistId:int}/vacation")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Vacation(int specialistId, DateOnly? firstDay, DateOnly? lastDay,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || firstDay is null || lastDay is null || firstDay > lastDay)
            return InvalidInput("Enter a valid first and last vacation day.");

        if (!await Db.InstallationSpecialists.AnyAsync(s => s.Id == specialistId, cancellationToken))
            return NotFound();

        Db.InstallationVacations.Add(new InstallationVacation
        {
            InstallationSpecialistId = specialistId, FirstDay = firstDay.Value, LastDay = lastDay.Value
        });
        await Db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Employees));
    }

    [HttpPost("{specialistId:int}/remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int specialistId, string kind, int entryId,
        CancellationToken cancellationToken)
    {
        var count = kind switch
        {
            "shift" => await Db.InstallationShifts.Where(x => x.Id == entryId &&
                x.InstallationSpecialistId == specialistId).ExecuteDeleteAsync(cancellationToken),
            "break" => await Db.InstallationBreaks.Where(x => x.Id == entryId &&
                x.InstallationSpecialistId == specialistId).ExecuteDeleteAsync(cancellationToken),
            "vacation" => await Db.InstallationVacations.Where(x => x.Id == entryId &&
                x.InstallationSpecialistId == specialistId).ExecuteDeleteAsync(cancellationToken),
            _ => 0
        };
        return count == 0 ? NotFound() : RedirectToAction(nameof(Employees));
    }

    private IActionResult InvalidInput(string message, string destination = nameof(Employees))
    {
        TempData["InstallationError"] = message;
        return RedirectToAction(destination);
    }
}

public record InstallationAdminPage(InstallationSettings Settings, IReadOnlyList<InstallationSpecialist> Specialists);
