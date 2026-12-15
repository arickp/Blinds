using Microsoft.EntityFrameworkCore;

namespace Blinds.Models;

[PrimaryKey(nameof(TenantId), nameof(ObjectId))]
public class AdminUser
{
    public Guid TenantId { get; set; }
    public Guid ObjectId { get; set; }
    public bool IsAdmin { get; set; }
}
