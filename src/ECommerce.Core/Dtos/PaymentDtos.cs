using ECommerce.Core.Entities;

namespace ECommerce.Core.Dtos;

/// <summary>Ask for a payment intent for an order.</summary>
public record CreateIntentRequest(int OrderId);

/// <summary>Hand a card token to the intent. In the sandbox any token except the decline ones succeeds.</summary>
public record ConfirmIntentRequest(string PaymentToken);

/// <summary>Give money back. Omit the amount to refund whatever is left.</summary>
public record RefundRequest(decimal? Amount = null, string Reason = "requested_by_customer");

/// <summary>What a client sees: no provider secrets, no card data.</summary>
public record PaymentIntentDto(
    string Id,
    int OrderId,
    decimal Amount,
    string Currency,
    string Status,
    string Provider,
    string? FailureCode,
    string? FailureMessage,
    decimal RefundedAmount,
    IReadOnlyList<PaymentAttemptDto> Attempts,
    IReadOnlyList<RefundDto> Refunds)
{
    public static PaymentIntentDto From(PaymentIntent intent) => new(
        intent.PublicId,
        intent.OrderId,
        intent.Amount,
        intent.Currency,
        intent.Status.ToString(),
        intent.Provider,
        intent.FailureCode,
        intent.FailureMessage,
        intent.RefundedAmount,
        intent.Attempts.OrderBy(a => a.CreatedAtUtc).Select(PaymentAttemptDto.From).ToList(),
        intent.Refunds.OrderBy(r => r.CreatedAtUtc).Select(RefundDto.From).ToList());
}

public record PaymentAttemptDto(
    DateTime CreatedAtUtc,
    string Status,
    string? CardBrand,
    string? CardLast4,
    string? ErrorCode,
    string? ErrorMessage)
{
    public static PaymentAttemptDto From(PaymentAttempt attempt) => new(
        attempt.CreatedAtUtc,
        attempt.Status.ToString(),
        attempt.CardBrand,
        attempt.CardLast4,
        attempt.ErrorCode,
        attempt.ErrorMessage);
}

public record RefundDto(string Id, decimal Amount, string Reason, bool Succeeded, DateTime CreatedAtUtc)
{
    public static RefundDto From(PaymentRefund refund) => new(
        refund.PublicId,
        refund.Amount,
        refund.Reason,
        refund.Succeeded,
        refund.CreatedAtUtc);
}
