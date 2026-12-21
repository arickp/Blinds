using Blinds.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Blinds.Tests;

public class PowerBISalesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("https://example.org")]
    public void InvalidConfigurationShowsSetup(string? value) =>
        Assert.Null(Page(value).Model);

    [Fact]
    public void UsesSecureEmbed()
    {
        var id = Guid.NewGuid().ToString();
        Assert.Equal($"https://app.powerbi.com/reportEmbed?reportId={id}&autoAuth=true", Page(id).Model);
    }

    [Fact]
    public void OpensPrivatePaginatedReport()
    {
        var id = Guid.NewGuid().ToString();
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["PowerBI:SalesReportId"] = id;
        config["PowerBI:Paginated"] = "true";
        using var controller = new AdminReportsController(null!, config, TimeProvider.System);
        var result = Assert.IsType<RedirectResult>(controller.PowerBI());
        Assert.Equal($"https://app.powerbi.com/groups/me/rdlreports/{id}", result.Url);
    }

    private static ViewResult Page(string? value)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["PowerBI:SalesReportId"] = value;
        using var controller = new AdminReportsController(null!, config, TimeProvider.System);
        return Assert.IsType<ViewResult>(controller.PowerBI());
    }
}
