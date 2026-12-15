using System.Text.Json;
using Blinds.Data;
using Microsoft.EntityFrameworkCore;

namespace Blinds.Models;

public record BookingRow(Guid Id, string Employee, string Address, DateTimeOffset Start,
    DateTimeOffset End, DateTimeOffset? BusyFrom, string Status, bool HasPdf, string? Payment);

public record BookingsPage(string TimeZoneId, string Filter, int PageNumber, int Pages,
    Dictionary<string, int> Counts, List<BookingRow> Rows)
{
    public static readonly string[] Filters = ["All", "Proposed", "Payment pending", "Confirmed", "Expired"];
    private const int PageSize = 50;

    public static bool CanDelete(QuoteDocument? quote, InstallationAppointment? slot,
        string expectedStatus, DateTimeOffset now)
    {
        if (quote?.BookingDeletedAt != null) return false;
        // An abandoned checkout without a saved Stripe session cannot collect payment.
        var abandoned = quote is { PaymentState: "Pending", SessionId: null } && quote.CheckoutDeadline <= now;
        if (!abandoned && (slot?.AwaitingPayment == true || quote?.PaymentState is "Pending" or "Processing"))
            return false;
        if (slot is { AwaitingPayment: false }) return expectedStatus == "Confirmed";
        if (quote?.ProposedInstallationJson is not string json) return false;
        var booking = JsonSerializer.Deserialize<InstallationBooking>(json);
        if (booking?.Proposal is not { } proposal) return false;
        return expectedStatus == (quote.PaymentState != null || proposal.Start <= now ? "Expired" : "Proposed");
    }

    public static async Task<BookingsPage> LoadAsync(BlindsDbContext db, DateTimeOffset now,
        string? filter, int pageNumber, CancellationToken ct)
    {
        var zone = await db.InstallationSettings.Select(s => s.TimeZoneId).SingleAsync(ct);
        var names = await db.InstallationSpecialists.ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var rows = new List<BookingRow>();

        // The calendar remains the sole authority for actual reservations. A quote may
        // have only a proposal, or a released hold whose appointment row is gone.
        var entries = await (from q in db.QuoteDocuments.AsNoTracking()
            join a in db.Calendar(now).AsNoTracking() on q.Id equals a.Id into slots
            from slot in slots.DefaultIfEmpty()
            where q.BookingDeletedAt == null && (q.ProposedInstallationJson != null || slot != null)
            select new { q.Id, q.ProposedInstallationJson, q.PaymentState, Slot = slot }).ToListAsync(ct);

        void AddSlot(InstallationAppointment slot, bool hasPdf, string? payment)
        {
            rows.Add(new(slot.Id, names.GetValueOrDefault(slot.InstallationSpecialistId) ?? "Former employee",
                slot.Address, slot.Start, slot.End, slot.BusyFrom,
                slot.AwaitingPayment ? "Payment pending" : "Confirmed", hasPdf, payment));
        }

        foreach (var entry in entries)
        {
            if (entry.Slot is { } slot)
            {
                AddSlot(slot, true, entry.PaymentState);
                continue;
            }
            if (entry.ProposedInstallationJson is not string json) continue;
            InstallationBooking? booking;
            try { booking = JsonSerializer.Deserialize<InstallationBooking>(json); }
            catch (JsonException) { continue; }
            if (booking?.Proposal is not { } proposal) continue;
            var expired = entry.PaymentState != null || proposal.Start <= now;
            rows.Add(new(entry.Id, proposal.SpecialistName, booking.Address, proposal.Start, proposal.End,
                null, expired ? "Expired" : "Proposed", true, entry.PaymentState));
        }

        // Retain stand-alone calendar entries that predate quote-linked bookings.
        var standalone = await db.Calendar(now).AsNoTracking()
            .Where(a => !db.QuoteDocuments.Any(q => q.Id == a.Id)).ToListAsync(ct);
        foreach (var slot in standalone) AddSlot(slot, false, null);

        var selected = Filters.FirstOrDefault(f => string.Equals(f, filter, StringComparison.OrdinalIgnoreCase)) ?? "All";
        var counts = Filters.ToDictionary(f => f, f => f == "All" ? rows.Count : rows.Count(r => r.Status == f));
        var pages = Math.Max(1, (counts[selected] + PageSize - 1) / PageSize);
        var page = Math.Clamp(pageNumber, 1, pages);
        // Upcoming work first, then history from newest to oldest. Filter before paging.
        var visible = rows.Where(r => selected == "All" || r.Status == selected)
            .OrderBy(r => r.End < now).ThenBy(r => r.End < now ? -r.Start.UtcTicks : r.Start.UtcTicks)
            .ThenBy(r => r.Id).Skip((page - 1) * PageSize).Take(PageSize).ToList();
        return new(zone, selected, page, pages, counts, visible);
    }
}
