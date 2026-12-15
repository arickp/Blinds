using Blinds.Controllers;
using Blinds.Data;
using Blinds.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

namespace Blinds.Tests;

public class BookingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private static async Task<BlindsDbContext> Database()
    {
        var db = new BlindsDbContext(new DbContextOptionsBuilder<BlindsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    [Fact]
    public async Task DeletedBookingPreservesQuoteButCannotBeListedOrDeletedAgain()
    {
        await using var db = await Database();
        var q = Proposal();
        db.Add(q);
        Assert.True(BookingsPage.CanDelete(q, null, "Proposed", Now));
        q.BookingDeletedAt = Now;
        await db.SaveChangesAsync();
        Assert.False(BookingsPage.CanDelete(q, null, "Proposed", Now));
        Assert.Empty((await BookingsPage.LoadAsync(db, Now, "All", 1, default)).Rows);
        Assert.NotEmpty((await db.QuoteDocuments.SingleAsync()).Pdf);
    }

    [Theory]
    [InlineData("Paid", false, "Confirmed", true)]
    [InlineData("Paid", false, "Proposed", false)]
    [InlineData("Pending", true, "Confirmed", false)]
    [InlineData("Processing", true, "Expired", false)]
    public void DeleteRechecksTheCurrentBooking(string payment, bool held, string expected, bool allowed)
    {
        var q = Proposal();
        q.PaymentState = payment;
        q.SessionId = "cs_test";
        var slot = new InstallationAppointment { Id = q.Id, Address = "Home", AwaitingPayment = held };
        Assert.Equal(allowed, BookingsPage.CanDelete(q, slot, expected, Now));
    }

    private static QuoteDocument Proposal(int days = 2)
    {
        var start = Now.AddDays(days);
        return new QuoteDocument { Id = Guid.NewGuid(), Pdf = "%PDF-example"u8.ToArray(),
            ProposedInstallationJson = JsonSerializer.Serialize(new InstallationBooking("Home",
                new InstallationProposal(1, "Employee", start, start.AddHours(1), start.AddMinutes(-30), 30, 130))) };
    }

    [Fact]
    public async Task ProposalBecomesOneBookingAndPreservesOriginalPdf()
    {
        await using var db = await Database();
        var q = Proposal();
        db.Add(q);
        db.Add(new QuoteDocument { Id = Guid.NewGuid(), Pdf = [] });
        await db.SaveChangesAsync();
        async Task<BookingRow> Only() => Assert.Single((await BookingsPage.LoadAsync(db, Now, "All", 1, default)).Rows);
        Assert.Equal("Proposed", (await Only()).Status);
        Assert.Empty(db.Calendar(Now));
        var slot = new InstallationAppointment { Id = q.Id, InstallationSpecialistId = 1,
            Address = "Home", AwaitingPayment = true, Start = Now.AddDays(2), End = Now.AddDays(2).AddHours(1) };
        db.Add(slot);
        q.PaymentState = "Pending";
        q.CheckoutDeadline = Now.AddMinutes(45);
        await db.SaveChangesAsync();
        Assert.Equal("Payment pending", (await Only()).Status);
        slot.AwaitingPayment = false;
        q.PaymentState = "Paid";
        await db.SaveChangesAsync();
        Assert.Equal("Confirmed", (await Only()).Status);
        var admin = new AdminInstallationsController(db, new ConfigurationBuilder().Build());
        var file = Assert.IsType<FileContentResult>(await admin.BookingPdf(q.Id, default));
        Assert.Equal(q.Pdf, file.FileContents);
        Assert.Empty(file.FileDownloadName);
        Assert.IsType<NotFoundResult>(await admin.BookingPdf(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task ReleasedAndPastProposalsStayVisibleAndFiltersPrecedePaging()
    {
        await using var db = await Database();
        for (var i = 1; i <= 51; i++) db.Add(Proposal(i));
        var released = Proposal(3);
        released.PaymentState = "Expired";
        db.Add(released);
        db.Add(Proposal(-1));
        await db.SaveChangesAsync();
        var page = await BookingsPage.LoadAsync(db, Now, "Expired", 1, default);
        Assert.Equal(53, page.Counts["All"]);
        Assert.Equal(2, page.Rows.Count);
        Assert.All(page.Rows, row => Assert.Equal("Expired", row.Status));
        Assert.Single((await BookingsPage.LoadAsync(db, Now, "Proposed", 2, default)).Rows);
    }
}
