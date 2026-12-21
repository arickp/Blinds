using System.Globalization;
using Blinds.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Reporting.NETCore;

namespace Blinds.Controllers;

public sealed record SalesRow(string Reference, DateTime QuoteDate, DateTime? PaidDate,
    int Estimated, string PaymentStatus, decimal Quoted, decimal Collected, decimal Refunds,
    int Converted, decimal Net, decimal? OrderValue);

public sealed record SalesReport(DateOnly StartDate, DateOnly EndDate, string Currency, string Status, List<SalesRow> Rows)
{
    public static readonly string[] Currencies = ["USD", "CAD", "EUR"];
    public static readonly string[] States = ["All", "Unpaid", "Pending", "Processing", "Paid", "Partially refunded", "Refunded", "Failed", "Expired"];
    public int Paid => Rows.Sum(x => x.Converted);
    public decimal Conversion => Rows.Count == 0 ? 0 : (decimal)Paid / Rows.Count;
    public decimal? Average => Rows.Average(x => x.OrderValue);

    /// <summary>Render the same embedded SSRS definition against preloaded, non-identifying rows.</summary>
    public byte[] Render(string format)
    {
        using var report = new LocalReport();
        using var stream = typeof(SalesReport).Assembly.GetManifestResourceStream("Blinds.Reports.SalesQuoteAnalysis.rdl")!;
        report.LoadReportDefinition(stream);
        report.DataSources.Add(new ReportDataSource("Sales", Rows));
        report.SetParameters(new ReportParameter[] {
            new("StartDate", StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new("EndDate", EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new("Currency", Currency), new("Status", Status)
        });
        return report.Render(format);
    }
}

[Route("admin/reports")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminReportsController(BlindsDbContext db, IConfiguration config, TimeProvider clock)
    : AdminController(db, config)
{
    [HttpGet("power-bi")]
    public IActionResult PowerBI()
    {
        var id = SettingsConfig["PowerBI:SalesReportId"];
        if (!Guid.TryParseExact(id, "D", out var reportId) || reportId == Guid.Empty)
            return View();

        if (SettingsConfig.GetValue<bool>("PowerBI:Paginated"))
            return Redirect($"https://app.powerbi.com/groups/me/rdlreports/{reportId:D}");

        var url = $"https://app.powerbi.com/reportEmbed?reportId={reportId:D}&autoAuth=true";
        return View(model: url);
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, DateOnly? start = null, DateOnly? end = null,
        string currency = "USD", string status = "All", string? export = null)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var first = start ?? today.AddDays(-29);
        var last = end ?? today;
        if (!ModelState.IsValid || first > last || last == DateOnly.MaxValue ||
            !SalesReport.Currencies.Contains(currency) || !SalesReport.States.Contains(status) ||
            export is not (null or "pdf" or "xlsx"))
            return BadRequest("Choose valid dates, currency and payment status.");

        var rows = await Db.Database.SqlQuery<SalesRow>(
            $"EXEC dbo.SalesQuoteAnalysis {first}, {last}, {currency}, {status}").ToListAsync(ct);
        var report = new SalesReport(first, last, currency, status, rows);
        if (export == null) return View(report);
        var pdf = export == "pdf";
        return File(report.Render(pdf ? "PDF" : "EXCELOPENXML"),
            pdf ? "application/pdf" : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Blinds-Sales-{currency}-{first:yyyyMMdd}-{last:yyyyMMdd}.{export}");
    }
}
