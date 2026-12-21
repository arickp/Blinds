namespace Blinds.Models;

/// <summary>The authoritative persisted quote, identified by its unguessable public reference.</summary>
public class QuoteDocument
{
    /// <summary>Verified owner. Unassigned legacy records are never visible to customers.</summary>
    [System.ComponentModel.DataAnnotations.MaxLength(254)]
    [Microsoft.EntityFrameworkCore.Unicode(false)]
    public string? CustomerEmail { get; set; }

    /// <summary>Set after the mail provider accepts the quote notification.</summary>
    public DateTimeOffset? EmailSentAt { get; set; }
    /// <summary>UTC time the worker created this quote. Historical estimates are marked separately.</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }
    public bool CreationDateEstimated { get; set; }
    /// <summary>Time of the first successful Stripe event. Older payment dates may be unknown.</summary>
    public DateTimeOffset? PaidAtUtc { get; set; }

    public Guid Id { get; set; }
    // Freeze the PDF amounts in minor units. Legacy PDFs have zero and cannot be charged.
    // Frozen product totals in checkout currency, independent of later catalog edits.
    public string? ProductTotalsJson { get; set; }
    public string? Style { get; set; }
    public long Subtotal { get; set; }
    public long Labor { get; set; }
    public string? Currency { get; set; }
    public string? SessionId { get; set; }
    public string? PaymentIntent { get; set; }
    public string? PaymentState { get; set; }
    public long TotalPaid { get; set; }
    public long Refunded { get; set; }
    public DateTimeOffset? CheckoutDeadline { get; set; }
    public required byte[] Pdf { get; set; }
    /// <summary>Retain the quoted details for audit while closing the booking and checkout.</summary>
    public DateTimeOffset? BookingDeletedAt { get; set; }
    public string? ProposedInstallationJson { get; set; }
}

/// <summary>Public catalog references only. The quote worker owns all prices.</summary>
public record CatalogItem(string Id, string ProductId);

/// <summary>Minimal verified facts sent to the worker instead of a customer payload.</summary>
public record PaymentNotice(string EventId, Guid QuoteId, string SessionId, string State,
    string? Intent, long Subtotal, long Total, string Currency, long Refund, DateTimeOffset? EventTimeUtc = null);
public record ProcessedPayment(string Id);
