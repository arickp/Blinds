# Blinds

Blinds is an ASP.NET Core application for quoting custom window blinds and scheduling installation. Customers can price several rooms in one quote, choose materials and motorized upgrades, and download an itemized PDF. Staff manage pricing, employee availability, travel charges, and bookings. Payments run in a Stripe sandbox.

[Open Blinds on Azure](https://blinds-avh6fbaafeabhdfu.westus3-01.azurewebsites.net/) · [Browse all screenshots](Screenshots/) · [Set up sandbox checkout](SANDBOX.md)

[Project summary (PDF)](docs/blinds-summary.pdf) - customer workflow, Azure architecture, local setup, and testing guide.

## Azure technologies

- **Azure App Service** hosts the ASP.NET Core web app, including the customer quote form, admin pages, and Stripe webhook endpoint.
- **Azure Service Bus** queues quote requests and verified payment events so the web app can respond while background work continues.
- **Azure Functions** processes those queues to generate quote PDFs, reconcile payments, and update installation reservations.

## Screenshots

| Screen | What to look for |
| --- | --- |
| [Checkout](Screenshots/Checkout.png) | Review the charges before sandbox payment. |
| [Pricing](Screenshots/Pricing.png) | Set material rates, motorization charges, and currency conversion fees. |
| [Transportation](Screenshots/Transportation.png) | Configure fuel costs and markups, then try an example round trip. |

## How a quote becomes a booking

1. **Measure and price.** The customer enters dimensions in inches or starts with saved blinds. The server calculates each blind's area, applies its material rate, rounds the line to cents, and adds any motor upgrade.
2. **Find an installation window.** The scheduler checks employee shifts, breaks, vacations, existing appointments, and driving time. The service area extends up to 100 driving miles from headquarters. Travel pricing uses the round trip from headquarters to the customer, regardless of the employee's previous stop.
3. **Generate the PDF.** The web app sends a request to Azure Service Bus. An Azure Function generates the PDF with QuestPDF and stores it with the quoted amounts in SQL Server. The status page checks automatically for the finished document.
4. **Reserve and confirm.** A proposal leaves the calendar open. Starting Checkout rechecks availability and holds the appointment. Stripe calculates tax at checkout. A verified payment event confirms the reservation. Expired or failed checkouts release unpaid holds.

Consider a two-bedroom estimate. The blinds and one motor upgrade total $671.04. Labor adds $130.00 and round-trip travel adds $5.72, bringing the estimate to **$806.76 before tax**.

## Run a local preview

Use Windows with the .NET 10 SDK, SQL Server Express LocalDB, and the EF Core 10 CLI (`dotnet ef`). The web project defaults to the local `BlindsDb` database. Check the connection string before applying migrations.

Run these commands in PowerShell from the folder containing [Blinds.slnx](Blinds.slnx).

```powershell
dotnet restore Blinds.slnx
dotnet ef database update --project Blinds --startup-project Blinds
dotnet user-secrets set "Quotes:UseLocalPreview" "true" --project Blinds
dotnet user-secrets set "Admin:EnableLocalAdmin" "true" --project Blinds
dotnet run --project Blinds --launch-profile https
```

Open [Request a quote](https://localhost:7028/quotes), sign in using the code printed in the local server console, enter a room and dimensions, select a material, and choose **Preview quote**. The web app renders the USD estimate locally. **View PDF** and **Download PDF** use the same temporary document. Links expire after 15 minutes or when the web app restarts.

Preview mode needs no Azure deployment, Functions worker, Google key, or Stripe account. It skips installation scheduling, travel, and payment.

### Local administration

To enable the Admin link for direct localhost requests in Development, run the following command and restart the web app.

```powershell
dotnet user-secrets set "Admin:EnableLocalAdmin" "true" --project Blinds
```

Start with [Business Details](https://localhost:7028/admin/business) to set the scheduling time zone and headquarters address. Add an employee and working hours under **Employees** before testing installation quotes. Enable travel billing under **Transportation** when ready. The calculator's example distance is never saved.

## Run the full workflow

Follow the [sandbox setup guide](SANDBOX.md) for Azure Service Bus, Google Routes, Stripe credentials, and webhook forwarding. Set `Quotes:UseLocalPreview` to `false`. Run the web app and Functions worker against the same database using the **Blinds + quote worker** profile in [Visual Studio](Blinds.slnLaunch).

| Project | Responsibility |
| --- | --- |
| [Blinds](Blinds/) | MVC pages, scheduling, admin controls, local PDF previews, Checkout, and webhook verification |
| [Blinds.Quotes.Functions](Blinds.Quotes.Functions/) | Processes `quote-requests` and `blinds-payments`, generates USD, EUR, or CAD quotes, and reconciles payments |
| [Blinds.Tests](Blinds.Tests/) | xUnit coverage for pricing, scheduling, PDF generation, bookings, payment events, and admin access |

Keep server credentials in User Secrets or deployment settings. Optional Google Places suggestions use a separate website-restricted `GooglePlaces:BrowserKey`. The server uses `GoogleRoutes:ApiKey` for driving distances and times. The **API Usage** page counts requests observed by this app and estimates costs using the rates you enter.

## Run the tests

```powershell
dotnet test Blinds.slnx --configuration Release
```

## Customer sign-in and quote delivery

Use HTTPS. Customers sign in with a six-digit email code. Each code is tied to the requesting browser, expires after ten minutes and allows five attempts. The demo uses one web instance with in-memory challenges. Restarting it invalidates outstanding codes.

The web app and Functions worker both read `Email__Connection` and `Email__Sender` from private settings. The worker also needs `PublicOrigin` set to the HTTPS site origin. Once a PDF is saved, the worker emails a link to its status and download page. Only the verified customer can open the link. A failed notification can retry from the committed quote. Preview PDFs do not generate emails.

For local development with local admin enabled and email delivery unconfigured, the code appears in the web server console on loopback. Keep the worker's email settings unset to avoid sending mail during local tests.

Set `QuoteQueueName` and `PaymentQueue` on both processes. Local development uses `quote-requests` and `blinds-payments`. Azure uses `quote-requests-azure` and `blinds-payments-azure`. Apply EF migrations through `QuoteNotification` before starting either process. Assign legacy records only after confirming their owner.

## Demo Mode

Open [Admin](https://blinds-avh6fbaafeabhdfu.westus3-01.azurewebsites.net/admin/business) to explore the admin tabs. The web setting `DemoMode` defaults to false and is enabled in Development and on the portfolio App Service. Set it to false to restore staff-only access and remove the red footer label.

Demo Mode bypasses admin identity checks for every visitor. Edits and deletions persist in the configured database and affect all visitors. Booking addresses and linked PDFs are public. Use only fictional data and a dedicated demo database. Customer pages still require sign-in. Disable Demo Mode before using real customer records.

When installation is available, new quotes include it by default. The service area uses the configured headquarters address. Only use a public business address because the quote form displays it. Checkout accepts Stripe test credentials only.

## License

[MIT License](LICENSE).
