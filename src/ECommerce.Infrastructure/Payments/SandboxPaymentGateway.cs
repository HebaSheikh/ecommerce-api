using System.Text.Json;
using ECommerce.Core.Interfaces;

namespace ECommerce.Infrastructure.Payments;

/// <summary>
/// The default gateway: a deterministic sandbox in the shape of a card processor. It moves no
/// money and contacts nothing. Test tokens decide the answer, so every path (success, decline,
/// insufficient funds, authentication required) can be exercised without an account anywhere.
/// </summary>
/// <remarks>
/// Webhooks are signed with the same scheme the live gateway uses, so the webhook endpoint,
/// its signature check and its repeat handling are the real code path, not a stub.
/// </remarks>
public class SandboxPaymentGateway : IPaymentGateway
{
    public const string DeclinedToken = "tok_decline";
    public const string InsufficientFundsToken = "tok_insufficient_funds";
    public const string AuthenticationRequiredToken = "tok_3ds_required";

    private readonly string _webhookSecret;

    public SandboxPaymentGateway(string webhookSecret) =>
        _webhookSecret = string.IsNullOrWhiteSpace(webhookSecret) ? "sandbox_webhook_secret" : webhookSecret;

    public string Name => "Sandbox";

    public Task<PaymentOutcome> ChargeAsync(PaymentCharge charge)
    {
        if (charge.Amount <= 0m || string.IsNullOrWhiteSpace(charge.PaymentToken))
        {
            return Task.FromResult(new PaymentOutcome(false, null, "invalid_request", "A positive amount and a payment token are required."));
        }

        return Task.FromResult(charge.PaymentToken switch
        {
            DeclinedToken => new PaymentOutcome(false, null, "card_declined", "The card was declined (sandbox)."),
            InsufficientFundsToken => new PaymentOutcome(false, null, "insufficient_funds", "The card has insufficient funds (sandbox)."),
            AuthenticationRequiredToken => new PaymentOutcome(false, null, "authentication_required", "The card needs the customer to authenticate first (sandbox).", RequiresAction: true),
            _ => new PaymentOutcome(true, $"pi_sandbox_{Guid.NewGuid():N}", CardBrand: "visa", CardLast4: "4242"),
        });
    }

    public Task<PaymentOutcome> RefundAsync(PaymentRefundRequest refund) =>
        Task.FromResult(refund.Amount <= 0m
            ? new PaymentOutcome(false, null, "invalid_request", "A refund needs a positive amount.")
            : new PaymentOutcome(true, $"re_sandbox_{Guid.NewGuid():N}"));

    public GatewayEvent ReadWebhook(string payload, string? signatureHeader, DateTimeOffset now)
    {
        if (!WebhookSignature.Verify(payload, signatureHeader, _webhookSecret, now))
        {
            throw new ServiceException("The webhook signature is missing, wrong or too old.", 400);
        }

        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        var eventId = root.TryGetProperty("id", out var id) ? id.GetString() : null;
        var type = root.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;

        if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(type))
        {
            throw new ServiceException("The webhook payload has no id or type.", 400);
        }

        string? reference = null;
        string? failure = null;

        if (root.TryGetProperty("data", out var data) && data.TryGetProperty("object", out var obj))
        {
            reference = obj.TryGetProperty("id", out var objectId) ? objectId.GetString() : null;

            if (obj.TryGetProperty("last_payment_error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                failure = error.TryGetProperty("message", out var message) ? message.GetString() : null;
            }
        }

        return new GatewayEvent(eventId, type, reference, failure);
    }

    /// <summary>The signature the sandbox would send for a payload. Used by tests and the demo docs.</summary>
    public string SignForTesting(string payload, DateTimeOffset timestamp) =>
        WebhookSignature.Sign(payload, _webhookSecret, timestamp);

    /// <summary>The JSON body the sandbox sends for a payment intent event.</summary>
    public static string EventPayload(string eventId, string type, string providerReference, string? failureMessage = null) =>
        JsonSerializer.Serialize(new
        {
            id = eventId,
            type,
            data = new
            {
                @object = new
                {
                    id = providerReference,
                    last_payment_error = failureMessage is null ? null : new { message = failureMessage },
                },
            },
        });
}
