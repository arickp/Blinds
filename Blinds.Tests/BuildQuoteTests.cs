extern alias QuoteWorker;

using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using QuestPDF.Infrastructure;
using Worker = QuoteWorker::Blinds.Quotes.Functions;
using WorkerDb = QuoteWorker::Blinds.Data.BlindsDbContext;

namespace Blinds.Tests;

public class BuildQuoteTests
{
    static BuildQuoteTests() => QuestPDF.Settings.License = LicenseType.Community;

    [Fact]
    public async Task RedeliveredQuoteDoesNotRepeatTheExchangeLookupOrWriteAnotherPdf()
    {
        await using var db = await CreateDatabaseAsync();
        using var rates = new RateEndpoint(HttpStatusCode.OK,
            """[{"date":"2026-12-15","base":"USD","quote":"EUR","rate":0.93}]""");
        using var http = CreateClient(rates);
        var worker = CreateWorker(db, http);
        var id = Guid.NewGuid();
        var message = Message(id, "EUR", "fr");

        await worker.Run(message, default);
        await worker.Run(message, default);

        var stored = Assert.Single(await db.QuoteDocuments.ToListAsync());
        Assert.Equal(id, stored.Id);
        Assert.True(stored.Pdf.AsSpan().StartsWith("%PDF-"u8));
        Assert.Equal("?base=USD&quotes=EUR", Assert.Single(rates.Requests).Query);
    }

    [Fact]
    public async Task UsdQuoteDoesNotCallTheExchangeRateApi()
    {
        await using var db = await CreateDatabaseAsync();
        using var rates = new RateEndpoint(HttpStatusCode.ServiceUnavailable, "");
        using var http = CreateClient(rates);

        await CreateWorker(db, http).Run(Message(Guid.NewGuid(), "USD", "en"), default);

        Assert.Single(await db.QuoteDocuments.ToListAsync());
        Assert.Empty(rates.Requests);
    }

    [Fact]
    public async Task UnavailableExchangeRateDoesNotPersistAnIncompleteQuote()
    {
        await using var db = await CreateDatabaseAsync();
        using var rates = new RateEndpoint(HttpStatusCode.ServiceUnavailable, "");
        using var http = CreateClient(rates);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => CreateWorker(db, http).Run(Message(Guid.NewGuid(), "CAD", "en"), default));

        Assert.Empty(await db.QuoteDocuments.ToListAsync());
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    [InlineData("CAD")]
    public async Task MixedMaterialsAndTwoMotorsRemainFrozenAtCheckout(string currency)
    {
        await using var db = await CreateDatabaseAsync();
        using var endpoint = new RateEndpoint(HttpStatusCode.OK,
            JsonSerializer.Serialize(new[] { new { date = "2026-12-15", @base = "USD", quote = currency, rate = .9317m } }));
        using var http = CreateClient(endpoint);
        var message = JsonSerializer.Serialize(new {
            requestId = Guid.NewGuid().ToString("N"), currency, language = "en",
            blinds = new[] {
                new { room = "Bedroom", width = 25, height = 60, materialId = 1, motorized = true },
                new { room = "Office", width = 10, height = 20, materialId = 2, motorized = false },
                new { room = "Hall", width = 20, height = 20, materialId = 6, motorized = true }
            }
        });
        await CreateWorker(db, http).Run(message, default);
        var q = await db.QuoteDocuments.SingleAsync();
        Assert.True(q.Pdf.AsSpan().StartsWith("%PDF-"u8));
        var lines = Blinds.Payments.CheckoutGateway.Lines(new Blinds.Models.QuoteDocument {
            Pdf = [], ProductTotalsJson = q.ProductTotalsJson, Currency = q.Currency, Subtotal = q.Subtotal
        }, await db.Set<QuoteWorker::Blinds.Models.CatalogItem>().ToDictionaryAsync(c => c.Id, c => c.ProductId));
        Assert.Equal(3, lines.Count);
        Assert.Equal(q.Subtotal, lines.Sum(l => l.PriceData.UnitAmount));
        if (currency == "USD")
        {
            Assert.Equal(50000L, q.Subtotal);
            var totals = JsonSerializer.Deserialize<Dictionary<string,long>>(q.ProductTotalsJson!)!;
            Assert.Equal(14400L, totals["Roller"]);
            Assert.Equal(5600L, totals["Blackout"]);
            Assert.Equal(30000L, totals["Motorization"]);
        }
        (await db.Materials.SingleAsync(m => m.Id == 1)).Rate = 1;
        await db.SaveChangesAsync();
        await CreateWorker(db, http).Run(message, default);
        Assert.Equal(q.Subtotal, (await db.QuoteDocuments.AsNoTracking().SingleAsync()).Subtotal);
    }

    [Theory]
    [InlineData("USD", 675)]
    [InlineData("CAD", 844)]
    [InlineData("EUR", 844)]
    public async Task TravelIsFrozenAsOneSeparateCheckoutLine(string currency, long expectedCents)
    {
        await using var db = await CreateDatabaseAsync();
        using var endpoint = new RateEndpoint(HttpStatusCode.OK,
            JsonSerializer.Serialize(new[] { new { date = "2026-12-15", @base = "USD", quote = currency, rate = 1.25m } }));
        using var http = CreateClient(endpoint);
        var start = DateTimeOffset.UtcNow.AddDays(2);
        var body = JsonSerializer.Serialize(new {
            requestId = Guid.NewGuid().ToString("N"), currency, language = "en",
            blinds = new[] { new { room = "Bedroom", width = 25, height = 60, materialId = 1 } },
            installation = new { address = "Example", proposal = new {
                specialistId = 1, specialistName = "Test", start, end = start.AddHours(1),
                travelStart = start.AddMinutes(-20), travelMinutes = 20, laborTotalUsd = 50m,
                travelMeters = 16093, travelTotalUsd = 6.75m, timeZoneId = "America/Chicago"
            }}
        });
        await CreateWorker(db, http).Run(body, default);
        var q = await db.QuoteDocuments.SingleAsync();
        Assert.Equal(currency == "USD" ? 17675L : 22094L, q.Subtotal);
        var lines = Blinds.Payments.CheckoutGateway.Lines(new Blinds.Models.QuoteDocument {
            Pdf = [], ProductTotalsJson = q.ProductTotalsJson, Currency = q.Currency,
            Labor = q.Labor, Subtotal = q.Subtotal
        }, new() { ["Labor"] = "labor", ["Roller"] = "roller" });
        var travel = Assert.Single(lines, l => l.PriceData.ProductData != null);
        Assert.Equal("Travel to your home", travel.PriceData.ProductData.Name);
        Assert.Equal("txcd_20030000", travel.PriceData.ProductData.TaxCode);
        Assert.Equal(expectedCents, travel.PriceData.UnitAmount);
        Assert.Equal(q.Subtotal, lines.Sum(l => l.PriceData.UnitAmount));
    }

    private static HttpClient CreateClient(RateEndpoint endpoint) =>
        new(endpoint) { BaseAddress = new Uri("https://rates.invalid/") };

    private static Worker.BuildQuote CreateWorker(WorkerDb db, HttpClient http) =>
        new(db, http, new Worker.QuoteDemoDelay(0, 0), NullLogger<Worker.BuildQuote>.Instance);

    private static string Message(Guid id, string currency, string language) => JsonSerializer.Serialize(new
    {
        requestId = id.ToString("N"),
        currency,
        language,
        blinds = new[] { new { room = "Office", width = 24m, height = 36m } }
    });

    private static async Task<WorkerDb> CreateDatabaseAsync()
    {
        var db = new WorkerDb(new DbContextOptionsBuilder<WorkerDb>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private sealed class RateEndpoint(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
