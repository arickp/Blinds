using Microsoft.EntityFrameworkCore;
using Blinds.Data;
using Blinds.Scheduling;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Microsoft.IdentityModel.Protocols.Configuration;
using Blinds;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
builder.Services.AddSingleton<PreviewDocuments>();
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews().AddDataAnnotationsLocalization(options =>
    options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UiText)));
builder.Services.AddDbContext<BlindsDbContext>(options =>
    options.AddInterceptors(new AzureSqlConnectionRetry()).UseSqlServer(builder.Configuration.GetConnectionString(Constants.BlindsConnectionName)
        ?? throw new InvalidOperationException("Configure the Blinds connection string.")));

// Register Azure Service Bus client
//
// In this app, we use Azure Service Bus when a customer requests a quote.
// The quote request is added to the queue. Then, an Azure Function is triggered by the
// queue to provide the quote.
builder.Services.AddSingleton(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var serviceBusNamespace = configuration[Constants.ServiceBusNamespace] 
        ?? throw new InvalidConfigurationException("Missing config: ServiceBus:Namespace");

    return new ServiceBusClient(serviceBusNamespace, new DefaultAzureCredential());
}
);

// Register Azure Service Bus sender
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<ServiceBusClient>().CreateSender(builder.Configuration["QuoteQueueName"] ?? Constants.QuoteQueueName));

builder.Services.AddRateLimiter(options => options.AddPolicy("places-count", context =>
    System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions {
            Window = TimeSpan.FromMinutes(1), PermitLimit = 200
        })));
builder.Services.AddSingleton<UsageCounter>();
builder.Services.AddTransient<RoutesCounter>();
builder.Services.AddHttpClient<GoogleTravelTime>(client => client.Timeout = TimeSpan.FromSeconds(10))
    .AddHttpMessageHandler<RoutesCounter>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AdminAccess>();
builder.Services.AddScoped<InstallationScheduler>();
builder.Services.AddScoped<Blinds.Payments.CheckoutGateway>();
builder.Services.AddKeyedSingleton<ServiceBusSender>("payments", (sp, _) =>
    sp.GetRequiredService<ServiceBusClient>().CreateSender(builder.Configuration["PaymentQueue"] ?? Constants.PaymentQueue));

builder.Services.AddMemoryCache();
builder.Services.AddAuthentication("Customer").AddCookie("Customer", options =>
{
    options.LoginPath = "/account/login";
    options.Cookie.Name = "Blinds.Customer";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;
});
builder.Services.AddRateLimiter(options => options.AddPolicy("login", context =>
    System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions {
            Window = TimeSpan.FromMinutes(10), PermitLimit = 20
        })));
var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("en")
    .AddSupportedCultures("en", "fr", "de", "es")
    .AddSupportedUICultures("en", "fr", "de", "es"));
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
