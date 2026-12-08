using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ECommerce.Core.Interfaces;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Payments;

/// <summary>
/// Talks to Stripe's REST API directly: create and confirm a PaymentIntent, refund it, and verify
/// the signature on its webhooks. No SDK, so the request and response shapes are visible here.
/// </summary>
/// <remarks>
/// This is the live gateway path, but the repository holds no keys: with no secret key configured
/// the gateway refuses to charge and the app uses the sandbox. The request shapes are covered by
/// tests against a stubbed HTTP handler; they have not been exercised against a live Stripe
/// account from here, because that needs an account and a real key.
/// </remarks>
public sealed class StripePaymentGateway : IPaymentGateway
{
    private readonly HttpClient _http;
    private readonly StripeOptions _options;

    public StripePaymentGateway(HttpClient http, IOptions<StripeOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public string Name => "Stripe";

    public async Task<PaymentOutcome> ChargeAsync(PaymentCharge charge)
    {
        if (!_options.IsConfigured)
        {
            throw new ServiceException("Stripe is not configured: set Payments:Stripe:SecretKey and WebhookSecret.", 503);
        }

        var form = new Dictionary<string, string>
        {
            ["amount"] = ToMinorUnits(charge.Amount).ToString(CultureInfo.InvariantCulture),
            ["currency"] = charge.Currency.ToLowerInvariant(),
            ["confirm"] = "true",
            ["capture_method"] = "automatic",
            ["payment_method"] = charge.PaymentToken,
            ["description"] = $"Order {charge.OrderReference}",
            ["metadata[order_id]"] = charge.OrderReference,
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.ApiBase}/v1/payment_intents")
        {
            Content = new FormUrlEncodedContent(form),
        };

        AddHeaders(request, charge.IdempotencyKey);

        using var response = await _http.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.PaymentRequired))
        {
            throw new ServiceException($"Stripe refused the charge request ({(int)response.StatusCode}).", 502);
        }

        return ReadIntent(body);
    }

    public async Task<PaymentOutcome> RefundAsync(PaymentRefundRequest refund)
    {
        if (!_options.IsConfigured)
        {
            throw new ServiceException("Stripe is not configured: set Payments:Stripe:SecretKey and WebhookSecret.", 503);
        }

        var form = new Dictionary<string, string>
        {
            ["payment_intent"] = refund.ProviderReference,
            ["amount"] = ToMinorUnits(refund.Amount).ToString(CultureInfo.InvariantCulture),
            ["reason"] = "requested_by_customer",
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.ApiBase}/v1/refunds")
        {
            Content = new FormUrlEncodedContent(form),
        };

        AddHeaders(request, refund.IdempotencyKey);

        using var response = await _http.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new ServiceException($"Stripe refused the refund ({(int)response.StatusCode}).", 502);
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var id = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        var status = root.TryGetProperty("status", out var statusElement) ? statusElement.GetString() : null;

        return new PaymentOutcome(
            status is "succeeded" or "pending",
            id,
            status is "succeeded" or "pending" ? null : "refund_failed",
            status is "succeeded" or "pending" ? null : $"Stripe reported the refund as {status}.");
    }

    public GatewayEvent ReadWebhook(string payload, string? signatureHeader, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
        {
            throw new ServiceException("Stripe webhooks are not configured: set Payments:Stripe:WebhookSecret.", 503);
        }

        if (!WebhookSignature.Verify(payload, signatureHeader, _options.WebhookSecret, now))
        {
            throw new ServiceException("The webhook signature is missing, wrong or too old.", 400);
        }

        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        var eventId = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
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

    private void AddHeaders(HttpRequestMessage request, string idempotencyKey)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.SecretKey);
        request.Headers.Add("Stripe-Version", _options.ApiVersion);
        request.Headers.Add("Idempotency-Key", string.IsNullOrWhiteSpace(idempotencyKey) ? Guid.NewGuid().ToString("N") : idempotencyKey);
    }

    private static PaymentOutcome ReadIntent(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        var id = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        var status = root.TryGetProperty("status", out var statusElement) ? statusElement.GetString() : null;

        string? brand = null;
        string? last4 = null;
        if (root.TryGetProperty("charges", out var charges) &&
            charges.TryGetProperty("data", out var data) &&
            data.ValueKind == JsonValueKind.Array &&
            data.GetArrayLength() > 0)
        {
            var charge = data[0];
            if (charge.TryGetProperty("payment_method_details", out var details) &&
                details.TryGetProperty("card", out var card))
            {
                brand = card.TryGetProperty("brand", out var brandElement) ? brandElement.GetString() : null;
                last4 = card.TryGetProperty("last4", out var last4Element) ? last4Element.GetString() : null;
            }
        }

        if (status == "succeeded")
        {
            return new PaymentOutcome(true, id, CardBrand: brand, CardLast4: last4);
        }

        if (status == "requires_action")
        {
            return new PaymentOutcome(false, id, "authentication_required",
                "The customer must authenticate the card before the payment can complete.",
                brand, last4, RequiresAction: true);
        }

        if (status == "processing")
        {
            return new PaymentOutcome(false, id, "processing",
                "Stripe is still processing the payment; the webhook will complete it.", brand, last4);
        }

        string? code = null;
        string? message = null;

        if (root.TryGetProperty("last_payment_error", out var error) && error.ValueKind == JsonValueKind.Object)
        {
            code = error.TryGetProperty("code", out var codeElement) ? codeElement.GetString() : null;
            message = error.TryGetProperty("message", out var messageElement) ? messageElement.GetString() : null;
        }

        return new PaymentOutcome(false, id, code ?? status ?? "failed",
            message ?? "The card was refused.", brand, last4);
    }

    /// <summary>Stripe works in the currency's smallest unit: 12.34 USD is 1234.</summary>
    public static long ToMinorUnits(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);
}
