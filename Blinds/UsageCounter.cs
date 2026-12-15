using Blinds.Data;
using Microsoft.EntityFrameworkCore;

namespace Blinds;

/// <summary>Keep counts separate from quote transactions, which can roll back after an API call.</summary>
public sealed class UsageCounter(IServiceScopeFactory scopes, TimeProvider clock, ILogger<UsageCounter> logger)
{
    public async Task RecordAsync(string service)
    {
        var day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BlindsDbContext>();
            db.Database.SetCommandTimeout(2);
            // HOLDLOCK protects the first insert of each day from concurrent requests.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                MERGE [ApiDays] WITH (HOLDLOCK) AS counter
                USING (SELECT {service} AS [Service], {day} AS [Day]) AS incoming
                ON counter.[Service] = incoming.[Service] AND counter.[Day] = incoming.[Day]
                WHEN MATCHED THEN UPDATE SET [Requests] = counter.[Requests] + 1
                WHEN NOT MATCHED THEN INSERT ([Service], [Day], [Requests])
                    VALUES (incoming.[Service], incoming.[Day], 1);
                """);
        }
        catch (Exception ex)
        {
            // A reporting outage must not prevent a customer from scheduling an installation.
            logger.LogWarning("Could not count {Service} request ({Reason})", service, ex.GetType().Name);
        }
    }
}

public sealed class RoutesCounter(UsageCounter counter) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var record = counter.RecordAsync("Routes");
        try { return await base.SendAsync(request, ct); }
        finally { await record; }
    }
}
