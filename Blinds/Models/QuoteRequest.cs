namespace Blinds.Models;

/// <summary>Queue contract shared by the web publisher and worker. Keep new fields optional for queued messages.</summary>
public record QuoteRequest(string RequestId, string? Currency, QuoteBlind[] Blinds, string? Language = null, InstallationBooking? Installation = null, string Style = "Roller", string? CustomerEmail = null);
public record QuoteBlind(string Room, decimal Width, decimal Height, int? MaterialId = null,
    bool Motorized = false)
{
    // Only the worker supplies pricing. Never accept posted or queued unit prices.
    [System.Text.Json.Serialization.JsonIgnore] public Material? Selection { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public decimal MotorCost { get; init; }
    public decimal MaterialCost(decimal fallback) => decimal.Round(Width * Height *
        (Selection?.Rate ?? fallback), 2, MidpointRounding.AwayFromZero);
}
