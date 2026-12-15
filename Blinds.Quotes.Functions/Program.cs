using Blinds;
using Blinds.Data;
using Blinds.Quotes.Functions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureAppConfiguration((_, settings) => settings.AddEnvironmentVariables())
    .ConfigureServices((context, services) =>
    {
        services.AddSingleton(QuoteDemoDelay.FromConfiguration(context.Configuration));
        services.AddDbContext<BlindsDbContext>(options => options.UseSqlServer(
            context.Configuration.GetConnectionString(Constants.BlindsConnectionName)
                ?? throw new InvalidOperationException("Configure ConnectionStrings__Blinds.")));
        services.AddSingleton(new HttpClient
        {
            BaseAddress = new Uri("https://api.frankfurter.dev/"),
            Timeout = TimeSpan.FromSeconds(10)
        });
    })
    .Build();

await host.RunAsync();
