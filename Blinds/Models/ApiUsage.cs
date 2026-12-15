using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Blinds.Models;

/// <summary>UTC daily totals only. No address, response, IP or credential is retained.</summary>
[PrimaryKey(nameof(Service), nameof(Day))]
public class ApiDay
{
    [MaxLength(12)] public string Service { get; set; } = "";
    public DateOnly Day { get; set; }
    public long Requests { get; set; }
}

public class ApiBudget
{
    [Key, MaxLength(12)] public string Service { get; set; } = "";
    [Range(0, 1000000000)] public int MonthlyAllowance { get; set; }
    [Range(1, 100)] public int WarnPercent { get; set; } = 80;
    [Precision(12, 4), Range(0, 100000)] public decimal? PricePerThousand { get; set; }
    public bool Paused { get; set; }

    public bool Warn(long count) => MonthlyAllowance > 0 && count * 100m >= MonthlyAllowance * (decimal)WarnPercent;
    public decimal? EstimatedUsd(long count) => Math.Max(0L, count - MonthlyAllowance) * PricePerThousand / 1000m;
}
