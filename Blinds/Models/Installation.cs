using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Blinds.Models;

/// <summary>Business-wide rules applied before comparing specialist availability.</summary>
public class InstallationSettings
{
    public int Id { get; set; } = 1;

    public bool TravelEnabled { get; set; }
    public bool FuelPerLiter { get; set; }
    public bool LitersPer100Km { get; set; }
    [Precision(9, 4), Range(0, 1000)] public decimal FuelPriceUsd { get; set; }
    [Precision(9, 4), Range(0, 1000)] public decimal FuelEfficiency { get; set; }
    [Precision(9, 2), Range(0, 10000)] public decimal TravelFlatUsd { get; set; }
    [Precision(9, 4), Range(0, 1000)] public decimal TravelMarkupPercent { get; set; }

    /// <summary>Normalize both independent unit choices to USD per mile. Never round the rate before multiplying.</summary>
    public decimal FuelCostPerMile()
    {
        if (FuelEfficiency <= 0 || FuelPriceUsd <= 0)
            throw new InvalidOperationException("Enter positive fuel price and efficiency.");
        const decimal litersPerUsGallon = 3.785411784m;
        if (!LitersPer100Km)
            return (FuelPerLiter ? FuelPriceUsd * litersPerUsGallon : FuelPriceUsd) / FuelEfficiency;
        var pricePerLiter = FuelPerLiter ? FuelPriceUsd : FuelPriceUsd / litersPerUsGallon;
        return pricePerLiter * FuelEfficiency * 1.609344m / 100m;
    }

    /// <summary>The flat fee applies once per visit. Percentage markup applies only to fuel.</summary>
    public decimal TravelCharge(int meters)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(meters);
        if (!TravelEnabled) return 0m;
        var miles = meters / 1609.344m;
        return decimal.Round(miles * FuelCostPerMile() * (1m + TravelMarkupPercent / 100m)
            + TravelFlatUsd, 2, MidpointRounding.AwayFromZero);
    }
    /// <summary>Wall-clock zone of the weekly calendar. Existing bookings retain their instants.</summary>
    [Required, MaxLength(128)] public string TimeZoneId { get; set; } = Constants.DefaultInstallationZone;
    [MaxLength(300)] public string? HeadquartersAddress { get; set; }
    [Range(0, 240)] public int BreakMinutesBetweenCustomers { get; set; }
    [Precision(9, 2), Range(0, 10000)] public decimal LaborMarkupFlatUsd { get; set; }
    [Precision(7, 4), Range(0, 100)] public decimal LaborMarkupPercent { get; set; }
}

public class InstallationSpecialist
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [Precision(9, 2), Range(0.01, 10000)] public decimal HourlyRateUsd { get; set; }
    public List<InstallationShift> Shifts { get; set; } = [];
    public List<InstallationBreak> Breaks { get; set; } = [];
    public List<InstallationVacation> Vacations { get; set; } = [];
}

public class InstallationShift
{
    public int Id { get; set; }
    public int InstallationSpecialistId { get; set; }
    public DayOfWeek Day { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
}

public class InstallationBreak
{
    public int Id { get; set; }
    public int InstallationSpecialistId { get; set; }
    public DayOfWeek? Day { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
}

public class InstallationVacation
{
    public int Id { get; set; }
    public int InstallationSpecialistId { get; set; }
    public DateOnly FirstDay { get; set; }
    public DateOnly LastDay { get; set; }
}

[Index(nameof(InstallationSpecialistId), nameof(Start))]
public class InstallationAppointment
{
    public Guid Id { get; set; }
    public int InstallationSpecialistId { get; set; }
    public bool AwaitingPayment { get; set; }
    public DateTimeOffset BusyFrom { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
    [MaxLength(300)] public required string Address { get; set; }
}
