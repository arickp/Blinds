using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.Mvc;
using Blinds.Models;
using Blinds.Data;
using Blinds.Quotes.Functions;
using Blinds.Scheduling;
using System.Text.Json;
using System.Data;
using Microsoft.EntityFrameworkCore;

namespace Blinds.Controllers;

/// <summary>Coordinates preview, asynchronous PDF generation and checkout using a random quote capability.</summary>
[Route("quotes")]
[Microsoft.AspNetCore.Authorization.Authorize]
public class QuotesController(
    BlindsDbContext db,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    InstallationScheduler scheduling,
    PreviewDocuments previews,
    Microsoft.Extensions.Localization.IStringLocalizer<UiText> text,
    ILogger<QuotesController> logger) : Controller
{
    private string Owner => User.Identity?.Name ?? throw new UnauthorizedAccessException();

    private bool UseLocalPreview => environment.IsDevelopment()
        && configuration.GetValue(Constants.QuotesUseLocalPreview, true);

    // A random reference selects one immutable preview. Never query the paid quote table here.
    [HttpGet("preview/{id:guid}/pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult PreviewPdf(Guid id, bool download = false)
    {
        if (!UseLocalPreview) return NotFound();
        if (previews.Find(id, Owner) is not byte[] pdf)
            return StatusCode(StatusCodes.Status410Gone, "Preview expired. Return to the quote form and preview again.");
        return download
            ? File(pdf, "application/pdf", $"blinds-preview-{id:N}.pdf")
            : File(pdf, "application/pdf");
    }

    private async Task LoadSpecialistsAsync(CancellationToken cancellationToken)
    {
        var installationEnabled = !UseLocalPreview &&
            !string.IsNullOrWhiteSpace(configuration[Constants.GoogleRoutesApiKey]);
        ViewData["InstallationEnabled"] = installationEnabled;
        if (installationEnabled)
        {
            var settings = await db.InstallationSettings.AsNoTracking().SingleAsync(cancellationToken);
            ViewData["Zone"] = settings.TimeZoneId;
            ViewData["Headquarters"] = settings.HeadquartersAddress?.Trim();
            ViewData["TravelEnabled"] = settings.TravelEnabled;
        }
        if (installationEnabled)
        {
            var employees = await db.InstallationSpecialists.OrderBy(s => s.Name).ThenBy(s => s.Id)
                .Select(s => new { s.Id, s.Name }).ToListAsync(cancellationToken);
            ViewData["Specialists"] = employees.Select(s =>
                new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(
                    PreferredSpecialistLabel(s.Name), s.Id.ToString())).ToList();
        }
    }

    /// <summary>Keep the employee ID as the selection value even when two names shorten to the same label.</summary>
    [NonAction]
    public static string PreferredSpecialistLabel(string name)
    {
        var parts = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return name.Trim();
        var initial = System.Globalization.StringInfo.GetNextTextElement(parts[^1]).ToUpperInvariant();
        return $"{parts[0]} {initial}.";
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var blinds = new List<BlindInput>();
        if (configuration.GetValue(Constants.QuotesLoadSavedBlinds, environment.IsDevelopment()))
        {
            blinds = await db.Blinds.AsNoTracking().Where(b => b.CustomerEmail == Owner)
                .OrderBy(blind => blind.Room)
                .ThenBy(blind => blind.Id)
                .Take(QuoteInput.MaxBlinds + 1)
                .Select(blind => new BlindInput
                {
                    MaterialId = blind.MaterialId, Motorized = blind.Motorized,
                    Room = blind.Room,
                    Width = blind.Width,
                    Height = blind.Height
                })
                .ToListAsync(cancellationToken);

            if (blinds.Count > QuoteInput.MaxBlinds)
            {
                ViewData["SavedBlindsLimitReached"] = true;
                blinds.RemoveAt(QuoteInput.MaxBlinds);
            }
        }

        if (blinds.Count == 0)
            blinds.Add(new BlindInput());

        ViewData["UseLocalPreview"] = UseLocalPreview;
        await LoadSpecialistsAsync(cancellationToken);
        return View(new QuoteInput { Blinds = blinds, IncludeInstallation = ViewData["InstallationEnabled"] is true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(
        QuoteInput input, CancellationToken cancellationToken)
    {
        ViewData["UseLocalPreview"] = UseLocalPreview;
        if (input.IncludeInstallation && input.Installation is null)
            ModelState.AddModelError(string.Empty, "Enter the installation address and availability.");

        var materials = await db.Materials.AsNoTracking().Where(m => m.Active)
            .ToDictionaryAsync(m => m.Id, cancellationToken);
        for (int i = 0; i < input.Blinds.Count; i++)
            if (!materials.ContainsKey(input.Blinds[i].MaterialId ?? 0))
                ModelState.AddModelError($"Blinds[{i}].MaterialId", "Choose an available material.");
        if (!ModelState.IsValid)
        {
            if (input.Blinds.Count == 0)
                input.Blinds.Add(new BlindInput());

            await LoadSpecialistsAsync(cancellationToken);
            return View(input);
        }

        if (UseLocalPreview)
        {
            var pricing = await db.QuotePricing.SingleAsync(cancellationToken);
            // Freeze the server-side rates once. The displayed total and both PDF actions
            // refer to this snapshot even if the admin edits prices in another tab.
            var previewId = Guid.NewGuid();
            var preview = new QuoteRequest($"PREVIEW-{previewId:N}", "USD", input.Blinds.Select(b =>
                new QuoteBlind(b.Room!.Trim(), b.Width!.Value, b.Height!.Value, b.MaterialId, b.Motorized)
                {
                    Selection = materials[b.MaterialId!.Value],
                    MotorCost = b.Motorized ? pricing.MotorUsd : 0m
                }).ToArray(), System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
            var total = QuotePdf.GetUsdTotal(preview, pricing.UsdPerSquareInch);
            previews.Store(previewId, Owner, QuotePdf.Create(preview, pricing.UsdPerSquareInch, total, null));
            ViewData["PreviewTotal"] = total;
            ViewData["PreviewId"] = previewId;
            logger.LogInformation("Previewed a quote for {BlindCount} blinds", input.Blinds.Count);
            return View(input);
        }

        InstallationBooking? installation = null;
        if (input.IncludeInstallation)
        {
            try
            {
                var proposal = await scheduling.FindAsync(input.Installation!, input.Blinds.Count, cancellationToken);
                if (proposal is null)
                    throw new InstallationUnavailableException("No specialist fits that window. Try a wider window or select any specialist.");

                installation = new InstallationBooking(input.Installation!.Address!.Trim(), proposal);
            }
            catch (Exception error) when (error is InstallationUnavailableException or HttpRequestException ||
                error is TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                ModelState.AddModelError(string.Empty, error is InstallationUnavailableException
                    ? error.Message : "Traffic estimates are temporarily unavailable. Please try again.");
                await LoadSpecialistsAsync(cancellationToken);
                return View(input);
            }
        }

        // Generate a random, unique ID for the quote request
        var requestId = Guid.NewGuid().ToString("N");

        // Create an object representing the quote request
        var message = new ServiceBusMessage(BinaryData.FromObjectAsJson(
            new QuoteRequest(requestId, input.Currency, input.Blinds.Select(blind =>
                new QuoteBlind(blind.Room!.Trim(), blind.Width!.Value, blind.Height!.Value, blind.MaterialId, blind.Motorized)).ToArray(),
                System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, installation, CustomerEmail: Owner),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)))
        {
            MessageId = requestId,
            ContentType = "application/json"
        };

        // Add quote request to queue
        try
        {
            var sender = HttpContext.RequestServices.GetRequiredService<ServiceBusSender>();
            // Claim materials before publishing. A timed-out send can still have reached the worker.
            var ids = input.Blinds.Select(b => b.MaterialId!.Value).Distinct().ToArray();
            await using (var tx = await db.Database.BeginTransactionAsync(cancellationToken))
            {
                var matched = await db.Materials.Where(m => ids.Contains(m.Id) && m.Active)
                    .ExecuteUpdateAsync(u => u.SetProperty(m => m.EverUsed, true), cancellationToken);
                if (matched != ids.Length)
                {
                    await tx.RollbackAsync(cancellationToken);
                    ModelState.AddModelError("", "A selected material is no longer available. Choose another.");
                    await LoadSpecialistsAsync(cancellationToken);
                    return View(input);
                }
                await tx.CommitAsync(cancellationToken);
            }
            await sender.SendMessageAsync(message, cancellationToken);
        }
        catch (Exception error) when (error is ServiceBusException or AuthenticationFailedException)
        {
            logger.LogError(error, "Could not queue quote request {RequestId}", requestId);
            ModelState.AddModelError(string.Empty, text["Your quote request could not be sent. Please try again."]);
            await LoadSpecialistsAsync(cancellationToken);
            return View(input);
        }

        logger.LogInformation("Queued quote request {RequestId} for {BlindCount} blinds",
            requestId, input.Blinds.Count);
        return RedirectToAction(nameof(Status), new { id = Guid.ParseExact(requestId, "N") });
    }

    // Poll only for the committed document. Never load the PDF or enqueue a second request.
    [HttpGet("{id:guid}/ready")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Ready(Guid id, CancellationToken cancellationToken) =>
        Json(await db.QuoteDocuments.AnyAsync(q => q.Id == id && q.CustomerEmail == Owner, cancellationToken));

    [HttpGet("{id:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Status(Guid id, CancellationToken cancellationToken)
    {
        var result = await db.QuoteDocuments.Where(quote => quote.Id == id && quote.CustomerEmail == Owner)
            .Select(quote => new { quote.BookingDeletedAt, quote.ProposedInstallationJson, quote.PaymentState, quote.SessionId, quote.CheckoutDeadline, quote.Subtotal, quote.Currency, quote.TotalPaid, quote.Refunded }).SingleOrDefaultAsync(cancellationToken);
        ViewData["QuoteReady"] = result is not null;
        var abandoned = result is { PaymentState: "Pending", SessionId: null } &&
            result.CheckoutDeadline <= DateTimeOffset.UtcNow;
        ViewData["Payment"] = abandoned ? "Expired" : result?.PaymentState;
        ViewData["BookingDeleted"] = result?.BookingDeletedAt != null;
        ViewData["Payable"] = result is { BookingDeletedAt: null, Subtotal: > 0, PaymentState: null or "Pending" }
            && !abandoned && Payments.CheckoutGateway.Configured(configuration);
        ViewData["Amount"] = $"{result?.Subtotal / 100m:N2} {result?.Currency}";
        ViewData["Paid"] = $"{result?.TotalPaid / 100m:N2} {result?.Currency}";
        ViewData["Refund"] = $"{result?.Refunded / 100m:N2} {result?.Currency}";
        if (result is { BookingDeletedAt: null, ProposedInstallationJson: string json })
        {
            ViewData["Installation"] = JsonSerializer.Deserialize<InstallationBooking>(json)?.Proposal;
            ViewData["InstallationConfirmed"] = await db.InstallationAppointments.AnyAsync(
                appointment => appointment.Id == id && !appointment.AwaitingPayment, cancellationToken);
        }
        return View(id);
    }

    [HttpPost("{id:guid}/checkout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(Guid id, [FromServices] Payments.CheckoutGateway gateway,
        CancellationToken cancellationToken)
    {
        if (!Payments.CheckoutGateway.Configured(configuration)) return StatusCode(503);
        try
        {
            // Serialize double clicks before rechecking the specialist's entire travel window.
            await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken))
            {
                var quote = await db.QuoteDocuments.FromSqlInterpolated(
                    $"SELECT * FROM [QuoteDocuments] WITH (UPDLOCK) WHERE Id = {id} AND CustomerEmail = {Owner}").SingleOrDefaultAsync(cancellationToken);
                if (quote is null || quote.Subtotal <= 0) return NotFound();
                if (quote.BookingDeletedAt != null) return RedirectToAction(nameof(Status), new { id });
                if (quote.PaymentState is null)
                {
                    quote.CheckoutDeadline = DateTimeOffset.UtcNow.AddMinutes(45);
                    if (quote.ProposedInstallationJson is string json)
                        await ReserveAsync(id, JsonSerializer.Deserialize<InstallationBooking>(json)!,
                            quote.CheckoutDeadline.Value, cancellationToken);
                    quote.PaymentState = "Pending";
                    await db.SaveChangesAsync(cancellationToken);
                }
                else if (quote.PaymentState != "Pending") return RedirectToAction(nameof(Status), new { id });
                await tx.CommitAsync(cancellationToken);
            }
            // The reservation is durable before contacting Stripe. Retries reuse the same quote key.
            var url = await gateway.OpenAsync(id, Url.Action(nameof(Status), "Quotes", new { id }, Request.Scheme)!, cancellationToken);
            if (url != null) return Redirect(url);
            TempData["InstallationError"] = "Checkout closed. Refresh for payment status or request a new quote.";
        }
        catch (Stripe.StripeException error)
        {
            logger.LogWarning("Checkout failed for {QuoteId} ({Code})", id, error.StripeError?.Code);
            TempData["InstallationError"] = "Checkout unavailable. Try again shortly.";
        }
        catch (Exception error) when (error is InstallationUnavailableException or HttpRequestException ||
            error is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            TempData["InstallationError"] = error is InstallationUnavailableException
                ? error.Message : "Could not confirm travel time. Please try again.";
        }

        return RedirectToAction(nameof(Status), new { id });
    }

    private async Task ReserveAsync(Guid id, InstallationBooking booking, DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var proposal = booking.Proposal;
        // Different quotes can compete for the same shift. Lock by specialist, not quote ID.
        var lockName = $"installation-specialist:{proposal.SpecialistId}";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = {lockName}, @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @result < 0 THROW 50001, 'Could not lock the installation calendar.', 1;
            """, cancellationToken);

        if (proposal.TravelStart <= deadline)
            throw new InstallationUnavailableException("Choose a later installation to allow time for checkout.");
            var confirmed = await scheduling.FindAsync(new InstallationInput
            {
                Address = booking.Address,
                Date = DateOnly.FromDateTime(proposal.Start.DateTime),
                Start = TimeOnly.FromDateTime(proposal.Start.DateTime),
                End = TimeOnly.FromDateTime(proposal.End.DateTime),
                SpecialistId = proposal.SpecialistId
            }, (int)(proposal.End - proposal.Start).TotalMinutes / Constants.InstallationMinutesPerBlind, cancellationToken, priceTravel: false);
            if (confirmed is null || confirmed.Start != proposal.Start || confirmed.TravelStart <= deadline)
                throw new InstallationUnavailableException("That installation time is no longer available. Request a new quote.");

            db.InstallationAppointments.Add(new InstallationAppointment
            {
                Id = id,
                AwaitingPayment = true,
                InstallationSpecialistId = confirmed.SpecialistId,
                BusyFrom = confirmed.TravelStart.ToUniversalTime(),
                Start = confirmed.Start.ToUniversalTime(),
                End = confirmed.End.ToUniversalTime(),
                Address = booking.Address
            });
    }

    [HttpGet("{id:guid}/pdf")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var pdf = await db.QuoteDocuments.Where(quote => quote.Id == id && quote.CustomerEmail == Owner)
            .Select(quote => quote.Pdf).SingleOrDefaultAsync(cancellationToken);

        return pdf is null ? NotFound() : File(pdf, "application/pdf", $"blinds-quote-{id:N}.pdf");
    }
}
