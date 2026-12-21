using Microsoft.EntityFrameworkCore;
using Blinds.Models;

namespace Blinds.Data;

/// <summary>Shared SQL model. Generate migrations from the web project and deploy before either process starts.</summary>
public class BlindsDbContext(DbContextOptions<BlindsDbContext> options) : DbContext(options)
{
    public DbSet<ApiDay> ApiDays => Set<ApiDay>();
    public DbSet<ApiBudget> ApiBudgets => Set<ApiBudget>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<Blind> Blinds => Set<Blind>();
    public DbSet<QuotePricing> QuotePricing => Set<QuotePricing>();
    public DbSet<QuoteDocument> QuoteDocuments => Set<QuoteDocument>();
    public DbSet<AdminUser> Users => Set<AdminUser>();

    public DbSet<InstallationSettings> InstallationSettings => Set<InstallationSettings>();
    public DbSet<InstallationSpecialist> InstallationSpecialists => Set<InstallationSpecialist>();
    public DbSet<InstallationShift> InstallationShifts => Set<InstallationShift>();
    public DbSet<InstallationBreak> InstallationBreaks => Set<InstallationBreak>();
    public DbSet<InstallationVacation> InstallationVacations => Set<InstallationVacation>();
    public DbSet<InstallationAppointment> InstallationAppointments => Set<InstallationAppointment>();

    /// <summary>
    /// A failed create call cannot have redirected the customer without a saved session ID.
    /// Ignore those abandoned holds after the deadline. For issued sessions only a verified
    /// expiry or failure can release the slot, as delayed payments can settle after checkout.
    /// </summary>
    public IQueryable<InstallationAppointment> Calendar(DateTimeOffset now) =>
        InstallationAppointments.Where(a => !a.AwaitingPayment ||
            QuoteDocuments.Any(q => q.Id == a.Id && (q.SessionId != null || q.CheckoutDeadline > now)));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuoteDocument>().Property(q => q.CreatedAtUtc)
            .HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
        modelBuilder.Entity<QuoteDocument>().HasIndex(q => new { q.Currency, q.CreatedAtUtc });

        modelBuilder.Entity<ApiBudget>().HasData(
            new ApiBudget { Service = "Places" }, new ApiBudget { Service = "Routes" });
        modelBuilder.Entity<Material>().HasData(
            new Material { Id = 1, Style = "Roller", Name = "Polyester", Rate = .08m },
            new Material { Id = 2, Style = "Roller", Name = "Linen", Rate = .12m },
            new Material { Id = 3, Style = "Venetian", Name = "Aluminum", Rate = .10m },
            new Material { Id = 4, Style = "Venetian", Name = "Faux Wood", Rate = .15m },
            new Material { Id = 5, Style = "Venetian", Name = "Real Wood", Rate = .22m },
            new Material { Id = 6, Style = "Blackout", Name = "Fabric", Rate = .14m },
            new Material { Id = 7, Style = "Blackout", Name = "Thermal", Rate = .18m });
        modelBuilder.Entity<ProcessedPayment>();
        modelBuilder.Entity<CatalogItem>().HasData(
            new CatalogItem("Roller", "prod_VoVTTl5a34lxQC"),
            new CatalogItem("Venetian", "prod_VoVT8aMPfjX7Q6"),
            new CatalogItem("Blackout", "prod_VoVTAoeyz6zzC0"),
            new CatalogItem("Labor", "prod_VoVTOLxOcg5r9d"),
            new CatalogItem("Measurement", "prod_VoVT4D0rvQLRn5"),
            new CatalogItem("Motorization", "prod_VoVTSGbQ3LBnuk"),
            new CatalogItem("Delivery", "prod_VoVTRB3CyZ6sd5"));
        modelBuilder.Entity<Models.InstallationSettings>().Property(x => x.TimeZoneId)
            .HasDefaultValue(Constants.DefaultInstallationZone);
        modelBuilder.Entity<Models.InstallationSettings>().HasData(new Models.InstallationSettings());
        modelBuilder.Entity<QuotePricing>().HasData(new QuotePricing
        {
            Id = Models.QuotePricing.DefaultId,
            UsdPerSquareInch = 0.10m
        });
    }
}
