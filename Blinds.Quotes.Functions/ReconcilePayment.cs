using Blinds.Data;
using Blinds.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Blinds.Quotes.Functions;

public class ReconcilePayment(BlindsDbContext db)
{
    [Function(nameof(ReconcilePayment))]
    public async Task Run([ServiceBusTrigger("%PaymentQueue%", Connection = Constants.ServiceBusTriggerConnection)]
        string body, CancellationToken ct)
    {
        var n = JsonSerializer.Deserialize<PaymentNotice>(body, JsonSerializerOptions.Web)!;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Lock the quote before checking the event ledger. The entire transition commits together.
        var q = await db.QuoteDocuments.FromSqlInterpolated(
            $"SELECT * FROM [QuoteDocuments] WITH (UPDLOCK) WHERE Id = {n.QuoteId}").SingleAsync(ct);
        if (await db.Set<ProcessedPayment>().AnyAsync(x => x.Id == n.EventId, ct)) return;
        var slot = await db.InstallationAppointments.SingleOrDefaultAsync(x => x.Id == q.Id, ct);
        Apply(q, n);
        if (slot is { AwaitingPayment: true })
        {
            if (q.PaymentState is "Failed" or "Expired" or "Refunded") db.Remove(slot);
            else if (q.TotalPaid > 0) slot.AwaitingPayment = false;
        }
        db.Add(new ProcessedPayment(n.EventId));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public static void Apply(QuoteDocument q, PaymentNotice n)
    {
        if (q.Id != n.QuoteId || q.Currency != n.Currency || q.PaymentState == null ||
            (q.PaymentIntent != null && n.Intent != null && n.Intent != q.PaymentIntent))
            throw new InvalidDataException("Payment identity mismatch.");
        if (n.State == "Refund")
        {
            // Charge notifications carry cumulative refunds and can precede checkout completion.
            if (n.Intent == null) throw new InvalidDataException("Refund missing intent.");
            q.PaymentIntent ??= n.Intent;
            q.Refunded = Math.Max(q.Refunded, n.Refund);
        }
        else
        {
            if (q.SessionId != n.SessionId || q.SessionId == null)
                throw new InvalidDataException("Wait for the matching session to be saved.");
            if (q.PaymentState is "Expired" or "Failed") return;
            if (n.State == "Paid")
            {
                if (n.Intent == null || n.Subtotal != q.Subtotal || n.Total < q.Subtotal)
                    throw new InvalidDataException("Checkout totals do not match the quote.");
                q.PaymentIntent = n.Intent;
                if (q.TotalPaid == 0)
                    q.PaidAtUtc ??= n.EventTimeUtc?.ToUniversalTime() ?? DateTimeOffset.UtcNow;
                q.TotalPaid = n.Total;
            }
            else if (q.TotalPaid == 0) q.PaymentState = n.State;
        }
        if (q.TotalPaid > 0)
            q.PaymentState = q.Refunded >= q.TotalPaid ? "Refunded" : q.Refunded > 0 ? "Partially refunded" : "Paid";
    }
}
