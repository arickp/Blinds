using System.Globalization;
using System.Resources;
using Blinds.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Blinds.Quotes.Functions;

public record ExchangeRate(DateOnly Date, string Base, string Quote, decimal Rate);

/// <summary>Rounds each room separately so printed line totals add up to the billable subtotal.</summary>
public static class QuotePdf
{
    private static readonly ResourceManager Text = new("Blinds.Resources.UiText", typeof(QuotePdf).Assembly);

    private static decimal LineTotal(QuoteBlind blind, decimal rate) =>
        blind.MaterialCost(rate) + blind.MotorCost;

    public static decimal GetUsdTotal(QuoteRequest request, decimal rate) =>
        request.Blinds.Sum(blind => LineTotal(blind, rate)) + (request.Installation?.Proposal.LaborTotalUsd ?? 0m)
            + (request.Installation?.Proposal.TravelTotalUsd ?? 0m);

    public static (decimal FeeUsd, decimal Converted) ConvertTotal(
        decimal usdTotal, decimal feePercent, decimal feeFlatUsd, decimal exchangeRate)
    {
        var feeUsd = decimal.Round(usdTotal * feePercent / 100m + feeFlatUsd,
            2, MidpointRounding.AwayFromZero);
        var converted = decimal.Round((usdTotal + feeUsd) * exchangeRate, 2, MidpointRounding.AwayFromZero);
        return (feeUsd, converted);
    }

    public static byte[] Create(QuoteRequest request, decimal rate, decimal usdTotal, ExchangeRate? exchange,
        decimal feePercent = 0m, decimal feeFlatUsd = 0m)
    {
        var culture = CultureInfo.GetCultureInfo(request.Language switch
        {
            "fr" => "fr-FR", "de" => "de-DE", "es" => "es-ES", _ => "en-US"
        });
        string Label(string key) => culture.TwoLetterISOLanguageName == "en"
            ? key : Text.GetString(key, culture) ?? key;
        string Format(string key, params object[] args) => string.Format(culture, Label(key), args);

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.Letter);
            page.Margin(42);
            page.DefaultTextStyle(style => style.FontSize(11));
            page.Header().Column(header =>
            {
                header.Item().Text(Label("Blinds quote")).FontSize(24).Bold().FontColor("#254637");
                header.Item().PaddingBottom(14).Text(Format("Reference: {0}", request.RequestId));
            });
            page.Content().Column(content =>
            {
                if (request.Blinds.All(b => b.Selection == null))
                    content.Item().Text(Format("Material rate: {0} USD per square inch", rate.ToString("0.0000", culture)));
                content.Item().PaddingVertical(12).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                    });
                    table.Header(header =>
                    {
                        foreach (var label in new[] { "Room", "Width (in)", "Height (in)", "USD" })
                            header.Cell().Background("#e7eee9").Padding(6).Text(Label(label)).Bold();
                    });
                    foreach (var blind in request.Blinds)
                    {
                        table.Cell().Padding(6).Column(cell =>
                        {
                            cell.Item().Text(blind.Room).Bold();
                            if (blind.Selection is { } m)
                                cell.Item().Text($"{m.Style} / {m.Name} · {m.Rate.ToString("0.####", culture)} USD/in²").FontSize(9);
                            if (blind.Motorized)
                                cell.Item().Text($"Motor +{blind.MotorCost.ToString("N2", culture)} USD").FontSize(9);
                        });
                        table.Cell().Padding(6).Text(blind.Width.ToString("0.##", culture));
                        table.Cell().Padding(6).Text(blind.Height.ToString("0.##", culture));
                        table.Cell().Padding(6).Text(LineTotal(blind, rate).ToString("N2", culture));
                    }
                });
                if (request.Installation is { } installation)
                {
                    var appointment = installation.Proposal;
                    content.Item().Text(Format("Installation (proposed): {0}", appointment.SpecialistName));
                    content.Item().Text($"{appointment.Start.ToString("g", culture)} – {appointment.End.ToString("t", culture)} {appointment.TimeZoneId}");
                    content.Item().Text(Format("Labor: {0} USD", appointment.LaborTotalUsd.ToString("N2", culture)));
                    if (appointment.TravelTotalUsd > 0)
                        content.Item().Text(Format("Travel to your home: {0} USD", appointment.TravelTotalUsd.ToString("N2", culture)) + $" ({(appointment.TravelMeters / 1609.344m).ToString("N1", culture)} mi round trip)");
                }
                if (request.Blinds.All(b => b.Selection == null)) content.Item().Text(request.Style + " Blinds");
                content.Item().Text(Format("Total: {0} USD", usdTotal.ToString("N2", culture))).Bold();
                if (exchange is not null)
                {
                    var (feeUsd, converted) = ConvertTotal(usdTotal, feePercent, feeFlatUsd, exchange.Rate);
                    content.Item().PaddingTop(5).Text(Format("Currency conversion fee: {0} USD",
                        feeUsd.ToString("N2", culture)));
                    content.Item().PaddingTop(5).Text(
                        Format("Price in your currency as of {0}: {1} {2}", exchange.Date.ToString("d", culture),
                            converted.ToString("N2", culture), exchange.Quote));
                }
                content.Item().PaddingTop(12).Text(Label(request.Installation is null ? "Material estimate only. Tax and installation are excluded." : "Estimate excludes tax. Installation is not booked until confirmed.")).FontSize(9);
            });
        })).GeneratePdf();
    }
}
