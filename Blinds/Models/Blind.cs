using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Blinds.Models;

/// <summary>Saved room dimensions in inches, before conversion into billable area.</summary>
public class Blind
{
    /// <summary>Verified owner. Unassigned legacy records are never visible to customers.</summary>
    [System.ComponentModel.DataAnnotations.MaxLength(254)]
    [Microsoft.EntityFrameworkCore.Unicode(false)]
    public string? CustomerEmail { get; set; }

    public int Id { get; set; }

    // A null selection preserves pre-catalog measurements without guessing the material.
    public int? MaterialId { get; set; }
    public Material? Material { get; set; }
    public bool Motorized { get; set; }

    [MaxLength(100)]
    public required string Room { get; set; }

    [Precision(10, 2)]
    public decimal Width { get; set; }

    [Precision(10, 2)]
    public decimal Height { get; set; }
}
