using System.ComponentModel.DataAnnotations;

namespace Blinds.Models;

/// <summary>Browser inputs describe dimensions and preferences only. Pricing is resolved by the worker.</summary>
public class QuoteInput
{

    public const int MaxBlinds = 50;
    public bool IncludeInstallation { get; set; }
    public InstallationInput? Installation { get; set; }

    [Required]
    [RegularExpression("^(USD|EUR|CAD)$")]
    public string Currency { get; set; } = "USD";

    [MinLength(1, ErrorMessage = "Add at least one blind.")]
    [MaxLength(MaxBlinds, ErrorMessage = "A quote can include up to 50 blinds.")]
    public List<BlindInput> Blinds { get; set; } = [];
}
