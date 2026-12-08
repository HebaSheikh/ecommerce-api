namespace ECommerce.Core.Entities;

/// <summary>Where a payment attempt has got to. Mirrors the shape a card network uses.</summary>
public enum PaymentIntentStatus
{
    /// <summary>Created and waiting for a card. No money has moved.</summary>
    RequiresPayment = 0,

    /// <summary>Sent to the provider and waiting for its answer.</summary>
    Processing = 1,

    /// <summary>The provider captured the money.</summary>
    Succeeded = 2,

    /// <summary>The provider refused it. A new attempt is allowed on the same order.</summary>
    Failed = 3,

    /// <summary>Given up on: the order was cancelled or paid another way.</summary>
    Canceled = 4
}

/// <summary>
/// One attempt to take the money for one order. The intent holds the amount the customer was
/// asked for; the order total can never be changed after an intent exists, so what was charged
/// and what was ordered cannot drift apart.
/// </summary>
public class PaymentIntent
{
    public int Id { get; set; }

    /// <summary>The identifier handed to clients and the provider, for example "pi_2f9c...".</summary>
    public string PublicId { get; set; } = string.Empty;

    public int OrderId { get; set; }

    public int UserId { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "USD";

    public PaymentIntentStatus Status { get; set; } = PaymentIntentStatus.RequiresPayment;

    /// <summary>"Sandbox" or "Stripe": which gateway handled it.</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>The provider's own identifier, for example "pi_3O...".</summary>
    public string? ProviderReference { get; set; }

    public string? FailureCode { get; set; }

    public string? FailureMessage { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public List<PaymentAttempt> Attempts { get; set; } = new();

    public List<PaymentRefund> Refunds { get; set; } = new();

    /// <summary>What has been given back so far. Never more than <see cref="Amount"/>.</summary>
    public decimal RefundedAmount => Refunds.Where(r => r.Succeeded).Sum(r => r.Amount);
}

/// <summary>One call to the provider, kept so a customer question can be answered from the record.</summary>
public class PaymentAttempt
{
    public int Id { get; set; }

    public int PaymentIntentId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public PaymentIntentStatus Status { get; set; }

    public string? ProviderReference { get; set; }

    public string? CardBrand { get; set; }

    public string? CardLast4 { get; set; }

    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>The idempotency key this attempt was made under, so a retry is recognisable.</summary>
    public string? IdempotencyKey { get; set; }
}

/// <summary>Money given back against a captured payment.</summary>
public class PaymentRefund
{
    public int Id { get; set; }

    public string PublicId { get; set; } = string.Empty;

    public int PaymentIntentId { get; set; }

    public decimal Amount { get; set; }

    public string Reason { get; set; } = string.Empty;

    public bool Succeeded { get; set; }

    public string? ProviderReference { get; set; }

    public string? FailureMessage { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// A provider webhook that has already been applied. Providers retry deliveries, so the event id
/// is stored and a repeat is acknowledged without applying it twice.
/// </summary>
public class ProcessedWebhookEvent
{
    public int Id { get; set; }

    public string EventId { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string Provider { get; set; } = string.Empty;

    public DateTime ReceivedAtUtc { get; set; }
}

/// <summary>
/// A stored answer for one idempotency key. A client that retries a request with the same key
/// gets the same answer instead of a second charge.
/// </summary>
public class IdempotencyRecord
{
    public int Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Endpoint { get; set; } = string.Empty;

    public int UserId { get; set; }

    /// <summary>Hash of the request body, so the same key with a different body is refused.</summary>
    public string RequestHash { get; set; } = string.Empty;

    public int StatusCode { get; set; }

    public string ResponseJson { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}
