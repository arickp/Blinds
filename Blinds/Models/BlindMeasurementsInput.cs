using System.ComponentModel.DataAnnotations;

namespace Blinds.Models;

public class BlindMeasurementsInput
{
    [Required(ErrorMessage = "Choose a blind type and material.")]
    public int? MaterialId { get; set; }
    public bool Motorized { get; set; }

    [Required]
    [Display(Name = "Width (inches)")]
    [Range(typeof(decimal), "0.01", "999.99", ParseLimitsInInvariantCulture = true)]
    [RegularExpression(@"^\d+([.,]\d{1,2})?$", ErrorMessage = "Enter a width with up to two decimal places.")]
    public decimal? Width { get; set; }

    [Required]
    [Display(Name = "Height (inches)")]
    [Range(typeof(decimal), "0.01", "999.99", ParseLimitsInInvariantCulture = true)]
    [RegularExpression(@"^\d+([.,]\d{1,2})?$", ErrorMessage = "Enter a height with up to two decimal places.")]
    public decimal? Height { get; set; }
}
