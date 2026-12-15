using Blinds.Controllers;
using Blinds.Data;
using Blinds.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blinds.Tests;

public class LocalPreviewTests
{
    private sealed class Host : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Blinds";
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public async Task OnlyTheMatchingCommittedQuoteIsReady()
    {
        await using var db = new BlindsDbContext(new DbContextOptionsBuilder<BlindsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        using var previews = new PreviewDocuments();
        var controller = new QuotesController(db, new ConfigurationBuilder().Build(), new Host(),
            null!, previews, null!, NullLogger<QuotesController>.Instance);
        controller.ControllerContext.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext {
            User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "a@example.com")], "test"))
        };
        var id = Guid.NewGuid();
        db.QuoteDocuments.Add(new QuoteDocument { CustomerEmail = "a@example.com", Id = id, Pdf = "%PDF-"u8.ToArray() });
        Assert.Equal(false, Assert.IsType<JsonResult>(await controller.Ready(id, default)).Value);
        await db.SaveChangesAsync();
        Assert.Equal(true, Assert.IsType<JsonResult>(await controller.Ready(id, default)).Value);
        controller.HttpContext.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "b@example.com")], "test"));
        Assert.Equal(false, Assert.IsType<JsonResult>(await controller.Ready(id, default)).Value);
        Assert.IsType<NotFoundResult>(await controller.Download(id, default));
        Assert.Equal(false, Assert.IsType<JsonResult>(await controller.Ready(Guid.NewGuid(), default)).Value);
    }

    [Fact]
    public async Task PreviewAndDownloadShareTheRenderedEstimateWithoutQueueOrStoredQuote()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        await using var db = new BlindsDbContext(new DbContextOptionsBuilder<BlindsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        using var previews = new PreviewDocuments();
        var host = new Host();
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var controller = new QuotesController(db, config, host, null!, previews, null!,
            NullLogger<QuotesController>.Instance);
        controller.ControllerContext.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext {
            User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "a@example.com")], "test"))
        };
        var result = Assert.IsType<ViewResult>(await controller.Index(new QuoteInput {
            Blinds = [
                new() { Room = "Bedroom", Width = 25, Height = 60, MaterialId = 1 },
                new() { Room = "Office", Width = 36, Height = 72, MaterialId = 6, Motorized = true }
            ]
        }, default));
        Assert.Equal(632.88m, result.ViewData["PreviewTotal"]);
        var id = Assert.IsType<Guid>(result.ViewData["PreviewId"]);
        var view = Assert.IsType<FileContentResult>(controller.PreviewPdf(id));
        Assert.Equal("application/pdf", view.ContentType);
        Assert.True(view.FileContents.AsSpan().StartsWith("%PDF-"u8));
        Assert.Empty(view.FileDownloadName);
        var download = Assert.IsType<FileContentResult>(controller.PreviewPdf(id, true));
        Assert.Same(view.FileContents, download.FileContents);
        Assert.EndsWith(".pdf", download.FileDownloadName);
        Assert.Empty(db.QuoteDocuments);
        Assert.Equal(410, Assert.IsType<ObjectResult>(controller.PreviewPdf(Guid.NewGuid())).StatusCode);
        config[Constants.QuotesUseLocalPreview] = "false";
        Assert.IsType<NotFoundResult>(controller.PreviewPdf(id));
        config[Constants.QuotesUseLocalPreview] = "true";
        host.EnvironmentName = "Production";
        Assert.IsType<NotFoundResult>(controller.PreviewPdf(id));
    }
}
