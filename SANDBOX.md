# Blinds sandbox checkout

## Start locally

1. Select a development SQL database for both projects. Review the SandboxCheckoutAndSchedulingZone migration. From the Blinds web project run `dotnet ef database update` against that development database. Restart the web app and the Functions host with matching builds. Existing PDFs lack frozen amounts and must be requoted to pay.
2. Add the queue `blinds-payments` alongside `quote-requests`. Give the web identity sender rights and the Functions identity receiver rights. Restrict queue send permission to trusted publishers. Set `ServiceBus__Namespace` for the web app and `ServiceBus__fullyQualifiedNamespace` for Functions. Both need `ConnectionStrings__Blinds`.
3. In the web project's Manage User Secrets, set `Quotes:UseLocalPreview` to false. Set `Stripe:SecretKey` to a sandbox credential with Checkout Session create/read access and product and tax settings read access for diagnostics. Set `GoogleRoutes:ApiKey` to a server-side Routes API credential for installation quotes. Use double underscores in environment variables. Keep secrets out of source and logs.
4. Sign into the same sandbox in the Stripe CLI. With the HTTPS profile and a trusted development certificate run the following in a separate terminal.

```powershell
stripe listen --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.async_payment_failed,checkout.session.expired,charge.refunded --forward-to https://localhost:7028/api/stripe/webhook
```

5. Save the listener signing secret as `Stripe:WebhookSecret` in web User Secrets. Restart the web app. For deployment create a sandbox destination at the same path under your public HTTPS origin and use its own signing secret. Restrict allowed hosts to trusted domains since Checkout return links use the app origin.
6. In Admin Installations select a time zone, headquarters, specialist shifts and rates. Test integrations checks product availability, tax settings, prior webhook processing and one potentially billable route using public landmarks. It never shows credentials.
7. Generate a new quote, download the PDF and compare its pre-tax total to Checkout. Use Stripe sandbox payment details only. Return and refresh until paid. Check the appointment switches from pending to confirmed. Resend the same event to verify idempotency. Test another quote by expiring its session in Stripe and verifying the calendar opens up.

## Operational notes

- Choose a type and material for each blind. Admin Pricing controls active materials, USD area rates and the flat motor upgrade per selected blind. Measurement, delivery and motorization are catalog references only. Currency fees and rounding residuals are allocated proportionally across material groups. Tax uses the Checkout billing address. Confirm tax sourcing before any production use.
- Quote links are bearer links. Keep them private. The return page cannot mark a quote paid. Signed Stripe payloads are reduced to payment facts and queued. The worker updates the quote, appointment and event ledger in one SQL transaction.
- Checkout lasts 45 minutes. Closing the browser keeps the slot available to the customer until Stripe reports expiry. A failed session creation with no saved session stops blocking the calendar at the deadline. Delayed payment methods can keep a slot pending longer. Monitor Service Bus dead letters and Stripe event deliveries. Replay failed events after fixing the underlying issue.
- Refunds update financial status. Review confirmed installation cancellations manually. A refund alone does not cancel a dispatched installer.
- For another sandbox replace the catalog mappings in SQL and the EF seed data. Never use live credentials.

