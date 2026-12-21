using System.Net.Http.Json;
using System.Text.Json;
using Azure.Communication.Email;
using Blinds.Data;
using Blinds.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Blinds.Quotes.Functions;

/// <summary>Consumes at-least-once deliveries. The request identifier doubles as the document primary key.</summary>
public class BuildQuote(BlindsDbContext db, HttpClient http, QuoteDemoDelay demoDelay, ILogger<BuildQuote> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Function(nameof(BuildQuote))]
    public async Task Run(
        [ServiceBusTrigger("%QuoteQueueName%", Connection = Constants.ServiceBusTriggerConnection)] string body,
        CancellationToken cancellationToken)
    {
        var request = JsonSerializer.Deserialize<QuoteRequest>(body, JsonOptions)
            ?? throw new InvalidDataException("Quote message was empty.");
        var currency = request.Currency ?? "USD";
        if (!Guid.TryParse(request.RequestId, out var requestId) || requestId == Guid.Empty || currency is not ("USD" or "EUR" or "CAD") ||
            request.Blinds is not { Length: >= 1 and <= 50 } ||
            request.Blinds.Any(blind => blind is null || string.IsNullOrWhiteSpace(blind.Room) ||
                blind.Room.Length > 100 || blind.Width is < 0.01m or > 999.99m ||
                blind.Height is < 0.01m or > 999.99m))
            throw new InvalidDataException("Quote message contains invalid measurements or currency.");

        if (await db.QuoteDocuments.AnyAsync(quote => quote.Id == requestId, cancellationToken))
        {
            await NotifyAsync(requestId, cancellationToken);
            return;
        }

        // Demonstration only: let the waiting state remain observable.
        await Task.Delay(demoDelay.NextDelay(), cancellationToken);

        var pricing = await db.QuotePricing.AsNoTracking()
            .SingleAsync(price => price.Id == QuotePricing.DefaultId, cancellationToken);

        // Resolve all IDs in one query. Older queue messages used one style and a global rate.
        var catalog = await db.Materials.AsNoTracking().ToDictionaryAsync(m => m.Id, cancellationToken);
        for (int i = 0; i < request.Blinds.Length; i++)
        {
            var line = request.Blinds[i];
            if (line.MaterialId is not int id) continue;
            if (!catalog.TryGetValue(id, out var material))
                throw new InvalidDataException("Unknown material.");
            request.Blinds[i] = line with { Selection = material, MotorCost = line.Motorized ? pricing.MotorUsd : 0m };
        }
        var usdTotal = QuotePdf.GetUsdTotal(request, pricing.UsdPerSquareInch);
        ExchangeRate? exchange = null;
        if (currency != "USD")
        {
            var rates = await http.GetFromJsonAsync<ExchangeRate[]>(
                $"v2/rates?base=USD&quotes={currency}", cancellationToken);
            exchange = rates?.SingleOrDefault(rate => rate.Base == "USD" && rate.Quote == currency);
            if (exchange is null || exchange.Rate <= 0 || exchange.Date == default)
                throw new InvalidDataException($"No usable USD to {currency} rate was returned.");
        }

        var subtotal = checked((long)(100m * (exchange is null ? usdTotal :
            QuotePdf.ConvertTotal(usdTotal, pricing.ConversionFeePercent, pricing.ConversionFeeFlatUsd, exchange.Rate).Converted)));
        var fx = exchange?.Rate ?? 1m;
        var labor = Cents((request.Installation?.Proposal.LaborTotalUsd ?? 0m) * fx);
        // The accepted proposal freezes travel, even if the route or fuel rate changes later.
        var travel = Cents((request.Installation?.Proposal.TravelTotalUsd ?? 0m) * fx);
        var products = GroupProducts(request, pricing.UsdPerSquareInch, subtotal - labor - travel, fx);
        if (travel > 0) products.Add("Travel", travel);
        db.QuoteDocuments.Add(new QuoteDocument
        {
            CustomerEmail = request.CustomerEmail,
            Id = requestId,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            Style = request.Style,
            Currency = currency.ToLowerInvariant(),
            // Use the same final rounding as the PDF, including conversion fees.
            Subtotal = subtotal,
            Labor = labor,
            ProductTotalsJson = JsonSerializer.Serialize(products),
            Pdf = QuotePdf.Create(request, pricing.UsdPerSquareInch, usdTotal, exchange,
                pricing.ConversionFeePercent, pricing.ConversionFeeFlatUsd),
            ProposedInstallationJson = request.Installation is null ? null : JsonSerializer.Serialize(request.Installation)
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            logger.LogInformation("Quote {RequestId} was already stored by another invocation", request.RequestId);
            return;
        }
        await NotifyAsync(requestId, cancellationToken);
        logger.LogInformation("Generated quote {RequestId} in {Currency}", request.RequestId, currency);
    }

    // A queue retry resumes after the PDF commit. Use the same provider operation ID on retries.
    private async Task NotifyAsync(Guid id, CancellationToken ct)
    {
        var connection = Environment.GetEnvironmentVariable("Email__Connection");
        var sender = Environment.GetEnvironmentVariable("Email__Sender");
        var origin = Environment.GetEnvironmentVariable("PublicOrigin");
        if (string.IsNullOrEmpty(connection) || string.IsNullOrEmpty(sender) ||
            !Uri.TryCreate(origin, UriKind.Absolute, out var site) || site.Scheme != "https") return;

        var quote = await db.QuoteDocuments.SingleAsync(x => x.Id == id, ct);
        if (quote.EmailSentAt != null || string.IsNullOrEmpty(quote.CustomerEmail)) return;
        var link = new Uri(site, $"/quotes/{id:N}");
        var message = new EmailMessage(sender, quote.CustomerEmail, new EmailContent("Your Blinds quote is ready")
        {
            PlainText = $"View your quote and download the PDF here: {link}\n\nSign in with this email address to open it. A quote does not confirm an installation."
        });
        var operation = await new EmailClient(connection).SendAsync(Azure.WaitUntil.Completed, message, id, ct);
        if (operation.Value.Status != EmailSendStatus.Succeeded)
            throw new InvalidOperationException("Quote notification failed.");
        quote.EmailSentAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private static long Cents(decimal usd) => checked((long)decimal.Round(usd * 100m, 0, MidpointRounding.AwayFromZero));

    public static Dictionary<string, long> GroupProducts(QuoteRequest request, decimal fallback, long available, decimal fx)
    {
        var totals = new Dictionary<string, long>();
        long motors = Math.Min(available, Cents(request.Blinds.Sum(b => b.MotorCost) * fx));
        if (motors > 0) totals["Motorization"] = motors;
        // Allocate conversion fees proportionally. Round cumulative targets so the last
        // group absorbs any fractional cent and Checkout always matches the printed quote.
        var groups = request.Blinds.GroupBy(b => b.Selection?.Style ?? request.Style)
            .ToDictionary(g => g.Key, g => g.Sum(b => b.MaterialCost(fallback)));
        decimal sum = groups.Values.Sum(), running = 0m;
        long allocated = 0;
        foreach (var (style, amount) in groups)
        {
            running += amount;
            var target = sum == 0 ? available - motors :
                (long)decimal.Round((available - motors) * running / sum, 0, MidpointRounding.AwayFromZero);
            if (target > allocated) totals[style] = target - allocated;
            allocated = target;
        }
        return totals;
    }
}

