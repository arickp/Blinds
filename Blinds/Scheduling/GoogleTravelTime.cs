using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace Blinds.Scheduling;

/// <summary>Calls Routes on the server so the browser never receives the credential.</summary>
public class GoogleTravelTime(HttpClient http, IConfiguration config)
{
    // Use traffic-independent distances for both service eligibility and travel pricing.
    public async Task<int> DistanceMetersAsync(string origin, string destination, CancellationToken ct) =>
        (await RouteAsync(origin, destination, null, ct)).Meters;

    public async Task<TimeSpan> EstimateAsync(string origin, string destination, DateTimeOffset departure,
        CancellationToken cancellationToken) =>
        (await RouteAsync(origin, destination, departure, cancellationToken)).Duration;

    private async Task<RouteEstimate> RouteAsync(string origin, string destination, DateTimeOffset? departure,
        CancellationToken cancellationToken)
    {
        var key = config[Constants.GoogleRoutesApiKey];
        if (string.IsNullOrWhiteSpace(key))
            throw new InstallationUnavailableException("Traffic estimates are not configured.");

        using var request = new HttpRequestMessage(HttpMethod.Post,
            "https://routes.googleapis.com/directions/v2:computeRoutes");
        request.Headers.Add("X-Goog-Api-Key", key);
        request.Headers.Add("X-Goog-FieldMask", "routes.duration,routes.distanceMeters");
        request.Content = JsonContent.Create(new
        {
            origin = new { address = origin },
            destination = new { address = destination },
            travelMode = "DRIVE",
            routingPreference = departure.HasValue ? "TRAFFIC_AWARE" : "TRAFFIC_UNAWARE",
            departureTime = departure?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture)
        }, options: new JsonSerializerOptions(JsonSerializerDefaults.Web) {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });

        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InstallationUnavailableException("The traffic service could not estimate this trip.");

        using var result = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);
        if (result is null || !result.RootElement.TryGetProperty("routes", out var routes) ||
            routes.GetArrayLength() == 0 ||
            !routes[0].TryGetProperty("distanceMeters", out var distance) ||
            !distance.TryGetInt32(out var meters) || meters < 0 ||
            !routes[0].TryGetProperty("duration", out var duration) ||
            duration.GetString() is not string raw || !raw.EndsWith('s') ||
            !double.TryParse(raw.AsSpan(0, raw.Length - 1), CultureInfo.InvariantCulture, out var seconds) ||
            !double.IsFinite(seconds) || seconds < 0)
            throw new InstallationUnavailableException("No driving route was found for this address.");

        return new RouteEstimate(TimeSpan.FromMinutes(Math.Ceiling(seconds / 60)), meters);
    }
}

public readonly record struct RouteEstimate(TimeSpan Duration, int Meters);

public sealed class InstallationUnavailableException(string message) : Exception(message);
