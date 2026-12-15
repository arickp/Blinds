using Blinds.Data;
using Blinds.Models;
using Microsoft.EntityFrameworkCore;
using Stripe;
using Stripe.Checkout;

namespace Blinds.Payments;

/// <summary>Build a single sandbox session from a frozen quote. No browser amounts are trusted.</summary>
public class CheckoutGateway(BlindsDbContext db, IConfiguration config)
{
    public static bool Configured(IConfiguration config) =>
        (config[Constants.StripeKey]?.StartsWith("sk_test_") == true ||
         config[Constants.StripeKey]?.StartsWith("rk_test_") == true) &&
        config[Constants.SigningSecret]?.StartsWith("whsec_") == true;

    public async Task<string?> OpenAsync(Guid id, string returnUrl, CancellationToken ct)
    {
        var q = await db.QuoteDocuments.SingleAsync(x => x.Id == id, ct);
        if (q.CheckoutDeadline <= DateTimeOffset.UtcNow || q.PaymentState != "Pending") return null;
        var service = new SessionService(new StripeClient(config[Constants.StripeKey]!));
        if (q.SessionId != null)
        {
            var existing = await service.GetAsync(q.SessionId, cancellationToken: ct);
            return existing.Status == "open" ? existing.Url : null;
        }

        var products = await db.Set<CatalogItem>().ToDictionaryAsync(x => x.Id, x => x.ProductId, ct);
        var metadata = new Dictionary<string, string> { ["blinds_quote"] = id.ToString("N") };
        var session = await service.CreateAsync(new SessionCreateOptions {
            Mode = "payment", SuccessUrl = returnUrl, CancelUrl = returnUrl,
            ExpiresAt = q.CheckoutDeadline!.Value.UtcDateTime,
            AutomaticTax = new() { Enabled = true },
            AdaptivePricing = new() { Enabled = false },
            BillingAddressCollection = "required",
            Metadata = metadata, PaymentIntentData = new() { Metadata = metadata },
            LineItems = Lines(q, products)
        }, new RequestOptions { IdempotencyKey = $"blinds-{id:N}" }, ct);
        if (session.Livemode || session.AmountSubtotal != q.Subtotal || session.Currency != q.Currency)
            throw new InvalidDataException("Unexpected checkout environment or subtotal.");
        q.SessionId = session.Id;
        await db.SaveChangesAsync(ct);
        return session.Url;
    }

    public static List<SessionLineItemOptions> Lines(QuoteDocument q, Dictionary<string,string> products)
    {
        SessionLineItemOptions Item(string key, long cents) => new() {
            Quantity = 1, PriceData = new() { Product = key == "Travel" ? null : products[key],
                // Keep the sandbox travel service distinct from shipping and installation labor.
                ProductData = key == "Travel" ? new() { Name = "Travel to your home", TaxCode = "txcd_20030000" } : null,
                Currency = q.Currency,
                UnitAmount = cents, TaxBehavior = "exclusive" }
        };
        // Pre-catalog PDFs keep their original single product and quoted amount.
        Dictionary<string, long> groups = q.ProductTotalsJson is string json
            ? System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, long>>(json)!
            : new() { [q.Style!] = q.Subtotal - q.Labor };
        if (q.Labor < 0 || groups.Values.Any(c => c <= 0) || groups.Values.Sum() + q.Labor != q.Subtotal)
            throw new InvalidDataException("Invalid quote split.");
        var lines = groups.Select(pair => Item(pair.Key, pair.Value)).ToList();
        if (q.Labor > 0) lines.Add(Item("Labor", q.Labor));
        return lines;
    }
}
