using ECommerce.Core.Dtos;

namespace ECommerce.Core.Interfaces;

/// <summary>What a gateway is asked to charge.</summary>
public record PaymentCharge(decimal Amount, string Currency, string OrderReference, string PaymentToken, string IdempotencyKey);

/// <summary>What a gateway is asked to give back.</summary>
public record PaymentRefundRequest(string ProviderReference, decimal Amount, string Currency, string IdempotencyKey);

/// <summary>The gateway's answer. <see cref="RequiresAction"/> means the customer must authenticate first.</summary>
public record PaymentOutcome(
    bool Succeeded,
    string? ProviderReference,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    string? CardBrand = null,
    string? CardLast4 = null,
    bool RequiresAction = false);

/// <summary>A provider event, already verified and reduced to what the engine acts on.</summary>
public record GatewayEvent(string EventId, string Type, string? ProviderReference, string? FailureMessage);

/// <summary>
/// A card gateway. Implementations must verify webhook signatures and must never log card data.
/// The sandbox implementation moves no money; the Stripe implementation talks to the live API
/// when configured with a secret key.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>"Sandbox" or "Stripe".</summary>
    string Name { get; }

    Task<PaymentOutcome> ChargeAsync(PaymentCharge charge);

    Task<PaymentOutcome> RefundAsync(PaymentRefundRequest refund);

    /// <summary>
    /// Verifies the signature and reads the event. Throws <see cref="ServiceException"/> with 400
    /// when the signature is missing, wrong or too old.
    /// </summary>
    GatewayEvent ReadWebhook(string payload, string? signatureHeader, DateTimeOffset now);
}

public interface IPaymentService
{
    Task<PaymentIntentDto> CreateIntentAsync(int userId, int orderId, string? idempotencyKey = null);

    Task<PaymentIntentDto> ConfirmAsync(int userId, string intentId, string paymentToken, string? idempotencyKey = null);

    Task<PaymentIntentDto> GetAsync(int userId, string intentId, bool isAdmin);

    Task<PaymentIntentDto> RefundAsync(int userId, string intentId, decimal? amount, string reason, bool isAdmin);

    /// <summary>Applies a provider webhook. Repeat deliveries are acknowledged and ignored.</summary>
    Task HandleWebhookAsync(string provider, string payload, string? signatureHeader);
}
