using System.Net;
using System.Text.Json;
using Blinds.Data;
using Microsoft.EntityFrameworkCore;

namespace Blinds;

/// <summary>Shared by the admin action filter and site navigation. Local access never grants a persistent role.</summary>
public sealed class AdminAccess(BlindsDbContext db, IConfiguration config, IWebHostEnvironment environment)
{
    public static bool AllowsLocal(HttpContext context, string environmentName, IConfiguration settings)
    {
        if (environmentName != Environments.Development ||
            !string.IsNullOrWhiteSpace(settings[Constants.AppServiceInstanceId]) ||
            !bool.TryParse(settings[Constants.EnableLocalAdmin], out var enabled) || !enabled)
            return false;

        // Check the actual peer and restrict the Host header to prevent DNS rebinding.
        // A local proxy can also appear as loopback, so reject forwarded traffic.
        var peer = context.Connection.RemoteIpAddress;
        if (peer is null || !IPAddress.IsLoopback(peer.IsIPv4MappedToIPv6 ? peer.MapToIPv4() : peer))
            return false;
        var request = context.Request;
        if (request.Headers.ContainsKey("Forwarded") ||
            request.Headers.Keys.Any(k => k.StartsWith("X-Forwarded-", StringComparison.OrdinalIgnoreCase)))
            return false;
        var host = request.Host.Host;
        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
    }

    /// <summary>Public portfolio mode gives every visitor access to the shared admin database.</summary>
    public bool DemoMode => config.GetValue<bool>("DemoMode");

    public bool IsAppService => !string.IsNullOrWhiteSpace(config[Constants.AppServiceInstanceId]);

    public async Task<bool> IsAdminAsync(HttpContext context, bool provision = false)
    {
        // Skip identity checks and role provisioning only for the shared demo.
        if (DemoMode) return true;

        var cancellationToken = context.RequestAborted;
        var request = context.Request;
        if (!IsAppService)
            return AllowsLocal(context, environment.EnvironmentName, config);

        if (request.Headers["X-MS-CLIENT-PRINCIPAL-IDP"].ToString() != "aad" ||
            !Guid.TryParse(config[Constants.AdminTenantId], out var allowedTenant))
            return false;

        var header = request.Headers["X-MS-CLIENT-PRINCIPAL"].ToString();
        Guid tenantId;
        Guid objectId;
        try
        {
            using var principal = JsonDocument.Parse(Convert.FromBase64String(header));
            var claims = principal.RootElement.GetProperty("claims").EnumerateArray().ToArray();
            string? Claim(string shortName, string fullName) => claims
                .Where(claim => claim.GetProperty("typ").GetString() is string type &&
                    (type == shortName || type == fullName))
                .Select(claim => claim.GetProperty("val").GetString()).FirstOrDefault();

            if (!Guid.TryParse(Claim("tid", "http://schemas.microsoft.com/identity/claims/tenantid"), out tenantId) ||
                !Guid.TryParse(Claim("oid", "http://schemas.microsoft.com/identity/claims/objectidentifier"), out objectId) ||
                tenantId != allowedTenant)
                return false;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return false;
        }

        if (Guid.TryParse(config[Constants.AdminBootstrapObjectId], out var bootstrapId) && objectId == bootstrapId)
        {
            // Rendering the navigation must never write a user record.
            if (!provision)
                return await db.Users.Where(u => u.TenantId == tenantId && u.ObjectId == objectId)
                    .Select(u => (bool?)u.IsAdmin).SingleOrDefaultAsync(cancellationToken) ?? true;

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO [Users] ([TenantId], [ObjectId], [IsAdmin])
                SELECT {tenantId}, {objectId}, CAST(1 AS bit)
                WHERE NOT EXISTS (
                    SELECT 1 FROM [Users] WITH (UPDLOCK, HOLDLOCK)
                    WHERE [TenantId] = {tenantId} AND [ObjectId] = {objectId}
                )
                """, cancellationToken);
        }

        return await db.Users.AnyAsync(user => user.TenantId == tenantId &&
            user.ObjectId == objectId && user.IsAdmin, cancellationToken);
    }
}
