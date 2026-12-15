namespace Blinds;

public static class Constants
{
    /// <summary>Queue shared by the quote publisher and PDF worker.</summary>
    public const string QuoteQueueName = "quote-requests";
    /// <summary>Functions binding prefix for the managed identity connection.</summary>
    public const string ServiceBusTriggerConnection = "ServiceBus";
    /// <summary>Worker environment key for the fully qualified Service Bus namespace.</summary>
    public const string ServiceBusTriggerNamespaceEnvironmentVariable = ServiceBusTriggerConnection + "__fullyQualifiedNamespace";
    /// <summary>Web app configuration path for the same namespace.</summary>
    public const string ServiceBusNamespace = "ServiceBus:Namespace";
    /// <summary>Named SQL connection shared by both processes.</summary>
    public const string BlindsConnectionName = "Blinds";
    /// <summary>Development shortcut that skips durable quotes and checkout.</summary>
    public const string QuotesUseLocalPreview = "Quotes:UseLocalPreview";
    /// <summary>Populate the measurements form from the saved blinds list.</summary>
    public const string QuotesLoadSavedBlinds = "Quotes:LoadSavedBlinds";
    /// <summary>Lower bound for the optional worker demo delay in seconds.</summary>
    public const string QuoteDemoDelayMinSeconds = "QuoteDemoDelayMinSeconds";
    /// <summary>Upper bound for the optional worker demo delay in seconds.</summary>
    public const string QuoteDemoDelayMaxSeconds = "QuoteDemoDelayMaxSeconds";
    /// <summary>Explicit opt-in for direct local development requests only.</summary>
    public const string EnableLocalAdmin = "Admin:EnableLocalAdmin";
    /// <summary>Entra tenant allowed to access administration.</summary>
    public const string AdminTenantId = "Admin:TenantId";
    /// <summary>Initial administrator object ID used before users are provisioned.</summary>
    public const string AdminBootstrapObjectId = "Admin:BootstrapObjectId";
    /// <summary>Website-restricted browser key. Never substitute the server's Routes credential.</summary>
    public const string GooglePlacesBrowserKey = "GooglePlaces:BrowserKey";
    /// <summary>Google Routes server credential for travel estimates.</summary>
    public const string GoogleRoutesApiKey = "GoogleRoutes:ApiKey";
    /// <summary>Initial zone for new installation settings and historical proposals.</summary>
    public const string DefaultInstallationZone = "America/Chicago";
    /// <summary>Maximum one-way driving distance from headquarters, including the boundary.</summary>
    public const decimal ServiceLimitMiles = 100m;
    /// <summary>On-site duration per blind, excluding travel and breaks.</summary>
    public const int InstallationMinutesPerBlind = 30;
    /// <summary>Azure host marker used to distinguish App Service from local runs.</summary>
    public const string AppServiceInstanceId = "WEBSITE_INSTANCE_ID";
    /// <summary>Only verified sandbox payment notifications enter this queue.</summary>
    public const string PaymentQueue = "blinds-payments";
    /// <summary>Server-only sandbox API credential.</summary>
    public const string StripeKey = "Stripe:SecretKey";
    /// <summary>Signing secret unique to the CLI listener or deployed destination.</summary>
    public const string SigningSecret = "Stripe:WebhookSecret";
}
