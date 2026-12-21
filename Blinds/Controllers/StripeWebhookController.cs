using Azure.Messaging.ServiceBus;
using Blinds.Models;
using Microsoft.AspNetCore.Mvc;
using Stripe;
using System.Text.Json;

namespace Blinds.Controllers;

[ApiController]
public class StripeWebhookController(IConfiguration config) : ControllerBase
{
    // Acknowledge only after Service Bus accepts the notification. Stripe retries transport failures.
    [HttpPost("/api/stripe/webhook")]
    [RequestSizeLimit(1048576)]
    public async Task<IActionResult> Receive([FromKeyedServices("payments")] ServiceBusSender sender, CancellationToken ct)
    {
        var secret = config[Constants.SigningSecret];
        if (string.IsNullOrEmpty(secret)) return StatusCode(503);
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(ct);
        if (!Request.Headers.TryGetValue("Stripe-Signature", out var signature)) return BadRequest();
        try { EventUtility.ValidateSignature(body, signature.ToString(), secret); }
        catch (Exception e) when (e is StripeException or FormatException or ArgumentException) { return BadRequest(); }
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        if (root.GetProperty("livemode").GetBoolean()) return BadRequest();
        var notice = Parse(root);
        if (notice != null)
            await sender.SendMessageAsync(new ServiceBusMessage(BinaryData.FromObjectAsJson(notice)) {
                MessageId = notice.EventId }, ct);
        return Ok();
    }

    public static PaymentNotice? Parse(JsonElement root)
    {
        var item = root.GetProperty("data").GetProperty("object");
        if (!item.TryGetProperty("metadata", out var meta) || meta.ValueKind != JsonValueKind.Object ||
            !meta.TryGetProperty("blinds_quote", out var key) || !Guid.TryParse(key.GetString(), out var id)) return null;
        var state = root.GetProperty("type").GetString() switch {
            "checkout.session.completed" or "checkout.session.async_payment_succeeded" =>
                item.GetProperty("payment_status").GetString() == "paid" ? "Paid" : "Processing",
            "checkout.session.expired" => "Expired",
            "checkout.session.async_payment_failed" => "Failed",
            "charge.refunded" => "Refund",
            _ => null
        };
        if (state == null) return null;
        long Amount(string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt64() : 0;
        return new(root.GetProperty("id").GetString()!, id, item.GetProperty("id").GetString()!, state,
            item.GetProperty("payment_intent").GetString(), Amount("amount_subtotal"), Amount("amount_total"),
            item.GetProperty("currency").GetString()!, Amount("amount_refunded"),
            root.TryGetProperty("created", out var created) && created.TryGetInt64(out var seconds)
                ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null);
    }
}
