using System.ComponentModel.DataAnnotations;

namespace Blinds.Models;

/// <summary>Requested times are local to the configured business calendar, independent of browser location.</summary>
public class InstallationInput
{
    [Required, StringLength(300)]
    public string? Address { get; set; }

    [Required] public DateOnly? Date { get; set; }
    [Required] public TimeOnly? Start { get; set; }
    [Required] public TimeOnly? End { get; set; }
    public int? SpecialistId { get; set; }
}

public record InstallationProposal(int SpecialistId, string SpecialistName, DateTimeOffset Start,
    DateTimeOffset End, DateTimeOffset TravelStart, int TravelMinutes, decimal LaborTotalUsd, string TimeZoneId = Constants.DefaultInstallationZone,
    int TravelMeters = 0, decimal TravelTotalUsd = 0m);

public record InstallationBooking(string Address, InstallationProposal Proposal);
