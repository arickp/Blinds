using Blinds.Controllers;

namespace Blinds.Tests;

public class SalesReportTests
{
    private static SalesReport Sample()
    {
        var day = new DateTime(2026, 12, 15);
        return new(new(2026,12,1), new(2026,12,31), "USD", "All", [
            new("DEMO0001", day, day.AddDays(1), 1, "Paid", 400, 432, 0, 1, 432, 400),
            new("DEMO0002", day, null, 1, "Unpaid", 230, 0, 0, 0, 0, null),
            new("DEMO0003", day, day, 1, "Partially refunded", 200, 216, 25, 1, 191, 200),
            new("DEMO0004", day, null, 1, "Expired", 125, 0, 0, 0, 0, null)
        ]);
    }

    [Fact]
    public void AveragesOnlyConvertedOrders()
    {
        var report = Sample();
        Assert.Equal(300m, report.Average);
        Assert.Equal(.5m, report.Conversion);
        report.Rows.Clear();
        Assert.Null(report.Average);
        Assert.Equal(0, report.Conversion);
    }

    [Theory]
    [InlineData("PDF", false)]
    [InlineData("EXCELOPENXML", false)]
    [InlineData("PDF", true)]
    public void RenderReport(string format, bool empty)
    {
        if (!OperatingSystem.IsWindows()) return;
        var report = Sample();
        if (empty) report.Rows.Clear();
        var bytes = report.Render(format);
        Assert.True(bytes.AsSpan().StartsWith(format == "PDF" ? "%PDF-"u8 : "PK"u8));
    }
}
