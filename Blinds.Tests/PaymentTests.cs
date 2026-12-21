extern alias QuoteWorker;
using Blinds.Models;
using Blinds.Payments;
using Worker = QuoteWorker::Blinds.Quotes.Functions.ReconcilePayment;
using Notice = QuoteWorker::Blinds.Models.PaymentNotice;
using Document = QuoteWorker::Blinds.Models.QuoteDocument;

namespace Blinds.Tests;

public class PaymentTests
{
    [Theory]
    [InlineData("usd")]
    [InlineData("cad")]
    [InlineData("eur")]
    public void LaborAndMaterialsMatchTheFrozenQuote(string currency)
    {
        var q = new QuoteDocument { Pdf = [], Style = "Venetian", Subtotal = 10123, Labor = 3021, Currency = currency };
        var lines = CheckoutGateway.Lines(q, new() { ["Venetian"] = "a", ["Labor"] = "b" });
        Assert.Equal(7102L, lines[0].PriceData.UnitAmount);
        Assert.Equal(3021L, lines[1].PriceData.UnitAmount);
        Assert.All(lines, l => Assert.Equal(currency, l.PriceData.Currency));
    }

    private readonly Document quote = new() { Pdf = [], Id = Guid.NewGuid(), SessionId = "cs",
        PaymentState = "Pending", Subtotal = 1000, Currency = "usd" };
    private Notice Event(string state) => new("evt", quote.Id, "cs", state, "pi", 1000, 1083, "usd", 0);

    [Fact]
    public void DuplicatePaymentsRetainOriginalTimestamp()
    {
        var paid = DateTimeOffset.Parse("2026-12-17T10:00:00Z");
        Worker.Apply(quote, Event("Paid") with { EventTimeUtc = paid });
        Worker.Apply(quote, Event("Paid") with { EventTimeUtc = paid.AddDays(1) });
        Assert.Equal(paid, quote.PaidAtUtc);
    }

    [Fact]
    public void DuplicateAndLateEventsDoNotUndoPayment()
    {
        foreach (var state in new[] { "Paid", "Paid", "Processing", "Expired", "Failed" })
            Worker.Apply(quote, Event(state));
        Assert.Equal("Paid", quote.PaymentState);
        Assert.Equal(1083, quote.TotalPaid);
    }

    [Fact]
    public void RefundBeforeCompletionIsRetained()
    {
        Worker.Apply(quote, Event("Refund") with { Refund = 1083 });
        Worker.Apply(quote, Event("Refund") with { Refund = 100 });
        Worker.Apply(quote, Event("Paid"));
        Assert.Equal("Refunded", quote.PaymentState);
    }

    [Fact]
    public void CompletedDoesNotMeanPaidForDelayedMethods()
    {
        using var json = System.Text.Json.JsonDocument.Parse($$"""
            { "id":"evt", "type":"checkout.session.completed", "data":{"object":{
              "id":"cs", "payment_intent":"pi", "payment_status":"unpaid", "currency":"usd",
              "metadata":{"blinds_quote":"{{quote.Id}}"}
            } } }
            """);
        Assert.Equal("Processing", Blinds.Controllers.StripeWebhookController.Parse(json.RootElement)?.State);
    }

    [Fact]
    public async Task OrphanHoldStopsBlockingButIssuedSessionWaitsForStripe()
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<Blinds.Data.BlindsDbContext>();
        Microsoft.EntityFrameworkCore.InMemoryDbContextOptionsExtensions.UseInMemoryDatabase(options, Guid.NewGuid().ToString());
        await using var db = new Blinds.Data.BlindsDbContext(options.Options);
        var now = DateTimeOffset.UtcNow;
        var q = new QuoteDocument { Id = Guid.NewGuid(), Pdf = [], CheckoutDeadline = now.AddMinutes(-1) };
        db.Add(q);
        db.Add(new InstallationAppointment { Id = q.Id, AwaitingPayment = true, Address = "Test" });
        await db.SaveChangesAsync();
        Assert.Empty(db.Calendar(now));
        q.SessionId = "cs_test";
        await db.SaveChangesAsync();
        Assert.Single(db.Calendar(now));
    }

    [Fact]
    public void WrongAmountOrSessionCannotConfirm()
    {
        Assert.Throws<InvalidDataException>(() => Worker.Apply(quote, Event("Paid") with { Subtotal = 800 }));
        Assert.Throws<InvalidDataException>(() => Worker.Apply(quote, Event("Paid") with { SessionId = "other" }));
        Assert.Equal("Pending", quote.PaymentState);
    }
}
