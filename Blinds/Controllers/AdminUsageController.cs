using Blinds.Data;
using Blinds.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Blinds.Controllers;

[Route("admin/usage")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminUsageController(BlindsDbContext db, IConfiguration config, TimeProvider clock)
    : AdminController(db, config)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = new DateOnly(today.Year, today.Month, 1).AddMonths(-5);
        return View(new UsageReport(today, await Db.ApiBudgets.AsNoTracking().OrderBy(b => b.Service).ToListAsync(ct),
            await Db.ApiDays.AsNoTracking().Where(d => d.Day >= start && d.Day <= today).ToListAsync(ct)));
    }

    [HttpPost("settings"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ApiBudget input, CancellationToken ct)
    {
        if (!ModelState.IsValid || input.Service is not ("Places" or "Routes"))
        {
            TempData["UsageError"] = "Check the allowance, price and warning percentage. No changes were saved.";
            return RedirectToAction(nameof(Index));
        }
        var budget = await Db.ApiBudgets.SingleAsync(x => x.Service == input.Service, ct);
        budget.MonthlyAllowance = input.MonthlyAllowance;
        budget.PricePerThousand = input.PricePerThousand;
        budget.WarnPercent = input.WarnPercent;
        budget.Paused = input.Service == "Places" && input.Paused;
        await Db.SaveChangesAsync(ct);
        TempData["UsageSaved"] = input.Service + " settings saved.";
        return RedirectToAction(nameof(Index));
    }
}

public record UsageReport(DateOnly Today, List<ApiBudget> Budgets, List<ApiDay> Days)
{
    public DateOnly Month => new(Today.Year, Today.Month, 1);
    public long Count(string service, DateOnly start, DateOnly end) =>
        Days.Where(d => d.Service == service && d.Day >= start && d.Day < end).Sum(d => d.Requests);
}

// Browser predictions are observed by the client. This endpoint accepts no counts or search text.
public class PlacesUsageController(UsageCounter counter) : Controller
{
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("places-count")]
    [HttpPost("/usage/places"), ValidateAntiForgeryToken, RequestSizeLimit(4096)]
    public async Task<IActionResult> Record()
    {
        await counter.RecordAsync("Places");
        return NoContent();
    }
}
