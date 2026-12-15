using System.ComponentModel.DataAnnotations;

namespace Blinds.Models;

public class BlindInput : BlindMeasurementsInput
{
    [Required]
    [StringLength(100)]
    public string? Room { get; set; }
}
