using System.ComponentModel.DataAnnotations;
using Blinds.Data;
using Blinds.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Blinds.Controllers;

/// <summary>Changes rates for future quotes only. Stored PDFs retain their original prices.</summary>
[Route("admin/pricing")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminPricingController(BlindsDbContext db, IConfiguration config) : AdminController(db, config)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var rate = await Db.QuotePricing.AsNoTracking().SingleAsync(cancellationToken);
        return View(new PricingInput
        {
            Materials = await Db.Materials.AsNoTracking().OrderBy(m => m.Style).ThenBy(m => m.Name).ToListAsync(cancellationToken),
            MotorUsd = rate.MotorUsd,
            ConversionFeePercent = rate.ConversionFeePercent,
            ConversionFeeFlatUsd = rate.ConversionFeeFlatUsd
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(PricingInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            input.Materials = await Db.Materials.AsNoTracking().ToListAsync(cancellationToken);
            return View(input);
        }

        var rate = await Db.QuotePricing.SingleAsync(cancellationToken);
        rate.MotorUsd = decimal.Round(input.MotorUsd!.Value, 2, MidpointRounding.AwayFromZero);
        rate.ConversionFeePercent = decimal.Round(input.ConversionFeePercent!.Value, 4, MidpointRounding.AwayFromZero);
        rate.ConversionFeeFlatUsd = decimal.Round(input.ConversionFeeFlatUsd!.Value, 2, MidpointRounding.AwayFromZero);
        await Db.SaveChangesAsync(cancellationToken);
        TempData["PricingSaved"] = true;
        return RedirectToAction(nameof(Index));
    }


    // Existing IDs retain their identity so edits cannot silently change saved blinds.
    [HttpPost("material")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMaterial(int id, string? style, string? name, decimal? rate, bool active)
    {
        if (!ModelState.IsValid || rate is null or < .0001m or > 9999m || decimal.Round(rate.Value, 4) != rate)
            return Invalid("Enter a positive USD rate with up to four decimal places.");
        if (id == 0)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 60 || !Material.Styles.Contains(style))
                return Invalid("Select a type and enter a material name.");
            if (await Db.Materials.AnyAsync(m => m.Style == style && m.Name == name))
                return Invalid("This material already exists. Edit its existing rate.");
            Db.Materials.Add(new Material { Style = style!, Name = name, Rate = rate.Value });
        }
        else
        {
            var item = await Db.Materials.FindAsync(id);
            if (item == null) return NotFound();
            item.Active = active;
            item.Rate = rate.Value;
        }
        try { await Db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Invalid("Material changed. Review the current rate and try again."); }
        TempData["PricingSaved"] = true;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("material/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMaterial(int id, CancellationToken ct)
    {
        // Recheck even for a forged POST or an old browser tab. The concurrency token
        // makes EF include the original usage flag in the DELETE predicate.
        var item = await Db.Materials.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (item == null) return NotFound();
        if (item.EverUsed != false || await Db.Blinds.AnyAsync(b => b.MaterialId == id, ct))
            return Invalid("Usage history prevents deletion. Turn off Active to retire this material.");

        Db.Materials.Remove(item);
        try { await Db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return Invalid("This material changed while you were editing. Review the refreshed list.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 547 })
        {
            return Invalid("This material is referenced by a saved record. Deactivate it instead.");
        }
        TempData["DeletedMaterial"] = $"{item.Style} · {item.Name}";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Invalid(string message)
    {
        TempData["MaterialError"] = message;
        return RedirectToAction(nameof(Index));
    }
}

public class PricingInput
{
    [Required]
    [Range(typeof(decimal), "0.01", "9999", ParseLimitsInInvariantCulture = true)]
    public decimal? MotorUsd { get; set; }
    public List<Material> Materials { get; set; } = [];

    [Required]
    [Range(typeof(decimal), "0", "100", ParseLimitsInInvariantCulture = true)]
    public decimal? ConversionFeePercent { get; set; }

    [Required]
    [Range(typeof(decimal), "0", "9999", ParseLimitsInInvariantCulture = true)]
    public decimal? ConversionFeeFlatUsd { get; set; }
}
