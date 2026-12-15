using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Blinds.Tests;

public class AdminAccessTests
{
    [Theory]
    [InlineData("Development", "true", "127.0.0.1", "localhost:7028", null, true)]
    [InlineData("Development", "true", "::1", "localhost", null, true)]
    [InlineData("Development", "true", "::ffff:127.0.0.1", "127.0.0.1", null, true)]
    [InlineData("Development", "true", "::1", "[::1]:7028", null, true)]
    [InlineData("Production", "true", "::1", "localhost", null, false)]
    [InlineData("Development", null, "::1", "localhost", null, false)]
    [InlineData("Development", "false", "::1", "localhost", null, false)]
    [InlineData("Development", "true", "::1", "localhost", "azure", false)]
    [InlineData("Development", "true", "192.168.0.3", "localhost", null, false)]
    [InlineData("Development", "true", "::1", "example.org", null, false)]
    [InlineData("Development", "true", null, "localhost", null, false)]
    public void LocalAccessRequiresAllConditions(string environment, string? enabled, string? peer,
        string host, string? azure, bool expected)
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            [Constants.EnableLocalAdmin] = enabled, [Constants.AppServiceInstanceId] = azure
        }).Build();
        var context = new DefaultHttpContext();
        context.Request.Host = new HostString(host);
        context.Connection.RemoteIpAddress = peer == null ? null : IPAddress.Parse(peer);
        Assert.Equal(expected, AdminAccess.AllowsLocal(context, environment, settings));
        context.Request.Headers["X-Forwarded-For"] = "127.0.0.1";
        Assert.False(AdminAccess.AllowsLocal(context, environment, settings));
    }
}
