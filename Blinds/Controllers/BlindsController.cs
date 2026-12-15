using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Blinds.Data;
using Blinds.Models;

namespace Blinds.Controllers;

/// <summary>Maintains saved measurements independently of immutable customer quotes.</summary>
[Microsoft.AspNetCore.Authorization.Authorize]
public class BlindsController(BlindsDbContext db, ILogger<BlindsController> logger) : Controller
{
    private string Owner => User.Identity?.Name ?? throw new UnauthorizedAccessException();

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var blinds = await db.Blinds.AsNoTracking().Where(b => b.CustomerEmail == Owner).Include(b => b.Material)
            .OrderByDescending(blind => blind.Id)
            .ToListAsync(cancellationToken);

        logger.LogInformation("Queried blinds list and loaded {BlindCount} blinds", blinds.Count);
        return View(blinds);
    }

    [HttpGet]
    public IActionResult Create() => View(new BlindInput());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BlindInput input, CancellationToken cancellationToken)
    {
        var material = await db.Materials.SingleOrDefaultAsync(m => m.Active && m.Id == input.MaterialId, cancellationToken);
        if (material == null)
            ModelState.AddModelError(nameof(input.MaterialId), "Choose an available material.");
        if (!ModelState.IsValid)
            return View(input);

        var blind = new Blind
        {
            CustomerEmail = Owner, MaterialId = input.MaterialId, Motorized = input.Motorized,
            Room = input.Room!.Trim(),
            Width = input.Width!.Value,
            Height = input.Height!.Value
        };

        material!.EverUsed = true;
        db.Blinds.Add(blind);
        if (!await TrySaveAsync(cancellationToken)) return View(input);
        logger.LogInformation("Added blind {BlindId}", blind.Id);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id, CancellationToken cancellationToken)
    {
        var input = await db.Blinds.AsNoTracking().Where(b => b.CustomerEmail == Owner)
            .Where(blind => blind.Id == id && blind.CustomerEmail == Owner)
            .Select(blind => new BlindMeasurementsInput
            {
                MaterialId = blind.MaterialId, Motorized = blind.Motorized,
                Width = blind.Width,
                Height = blind.Height
            })
            .SingleOrDefaultAsync(cancellationToken);

        logger.LogInformation("Queried blind {BlindId} for editing (found: {BlindFound})", id, input is not null);
        return input is null ? NotFound() : View(input);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        [FromRoute] int id, BlindMeasurementsInput input, CancellationToken cancellationToken)
    {
        var blind = await db.Blinds.SingleOrDefaultAsync(blind => blind.Id == id && blind.CustomerEmail == Owner, cancellationToken);
        logger.LogInformation("Queried blind {BlindId} for an update (found: {BlindFound})", id, blind is not null);
        if (blind is null)
            return NotFound();

        var material = await db.Materials.SingleOrDefaultAsync(m => m.Active && m.Id == input.MaterialId, cancellationToken);
        if (material == null)
            ModelState.AddModelError(nameof(input.MaterialId), "Choose an available material.");
        if (!ModelState.IsValid)
            return View(input);

        material!.EverUsed = true;
        blind.MaterialId = input.MaterialId;
        blind.Motorized = input.Motorized;
        blind.Width = input.Width!.Value;
        blind.Height = input.Height!.Value;
        if (!await TrySaveAsync(cancellationToken)) return View(input);
        logger.LogInformation("Saved edit for blind {BlindId}", id);

        return RedirectToAction(nameof(Index));
    }
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateException error) when (error is DbUpdateConcurrencyException ||
            error.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 547 })
        {
            ModelState.AddModelError("MaterialId", "The catalog changed. Check your selection and save again.");
            return false;
        }
    }
}
