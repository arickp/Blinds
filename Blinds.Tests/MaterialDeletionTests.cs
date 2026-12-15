using Blinds.Controllers;
using Blinds.Data;
using Blinds.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blinds.Tests;

public class MaterialDeletionTests
{
    private static BlindsDbContext Create() => new(new DbContextOptionsBuilder<BlindsDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static AdminPricingController Admin(BlindsDbContext db) =>
        new(db, new ConfigurationBuilder().Build()) {
            TempData = new TempDataDictionary(new DefaultHttpContext(), new MemoryTemp())
        };

    private class MemoryTemp : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(null, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task OnlyVerifiedUnusedCanBeRemoved(bool? used, bool referenced, bool deleted)
    {
        await using var db = Create();
        db.Add(new Material { Id = 42, EverUsed = used });
        if (referenced) db.Add(new Blind { Room = "Office", MaterialId = 42 });
        await db.SaveChangesAsync();
        await Admin(db).DeleteMaterial(42, default);
        Assert.Equal(deleted, !await db.Materials.AnyAsync());
    }

    [Fact]
    public async Task SwitchingMaterialsPreservesHistory()
    {
        await using var db = Create();
        db.AddRange(new Material { Id = 41 }, new Material { Id = 42 });
        await db.SaveChangesAsync();
        var blinds = new BlindsController(db, NullLogger<BlindsController>.Instance);
        blinds.ControllerContext.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext {
            User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "a@example.com")], "test"))
        };
        await blinds.Create(new BlindInput { Room = "Hall", Width = 10, Height = 12, MaterialId = 41 }, default);
        var id = (await db.Blinds.SingleAsync()).Id;
        await blinds.Edit(id, new BlindMeasurementsInput { Width = 10, Height = 12, MaterialId = 42 }, default);
        await Admin(db).DeleteMaterial(41, default);
        Assert.True((await db.Materials.SingleAsync(m => m.Id == 41)).EverUsed);
        Assert.Equal(42, (await db.Blinds.SingleAsync()).MaterialId);
    }
}
