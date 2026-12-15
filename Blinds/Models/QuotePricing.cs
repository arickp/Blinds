using Microsoft.EntityFrameworkCore;

namespace Blinds.Models;

/// <summary>Baseline USD rate and currency fees used when generating the PDF.</summary>
public class QuotePricing
{
    [Precision(11, 2)] public decimal MotorUsd { get; set; } = 150m;
    public const int DefaultId = 1;
    public int Id { get; set; }

    [Precision(9, 4)]
    public decimal UsdPerSquareInch { get; set; }

    [Precision(7, 4)]
    public decimal ConversionFeePercent { get; set; }

    [Precision(11, 2)]
    public decimal ConversionFeeFlatUsd { get; set; }
}

/// <summary>Each material belongs to exactly one Stripe product family.</summary>
[Index(nameof(Style), nameof(Name), IsUnique = true)]
public class Material
{
    public int Id { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(20)] public string Style { get; set; } = "";
    [System.ComponentModel.DataAnnotations.MaxLength(60)] public string Name { get; set; } = "";
    [Precision(9, 4)] public decimal Rate { get; set; }
    // False means verified unused. Null marks pre-tracking records with incomplete history.
    [System.ComponentModel.DataAnnotations.ConcurrencyCheck] public bool? EverUsed { get; set; } = false;
    public bool Active { get; set; } = true;

    public static readonly string[] Styles = ["Roller", "Venetian", "Blackout"];
}
