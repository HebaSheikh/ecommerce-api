using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Services;

/// <summary>
/// The payment lifecycle: an intent per order, attempts against it, refunds against a captured
/// payment, provider webhooks, and idempotency so a retried request cannot charge twice.
/// </summary>
/// <remarks>
/// Money rules enforced here: an intent is created for the order total and cannot be changed
/// afterwards; an order is only marked paid by a captured payment (or a verified webhook);
/// refunds can never exceed what was captured.
/// </remarks>
public class PaymentService : IPaymentService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ECommerceDbContext _db;
    private readonly IReadOnlyDictionary<string, IPaymentGateway> _gateways;
    private readonly string _activeProvider;
    private readonly INotificationService? _notifications;

    public PaymentService(
        ECommerceDbContext db,
        IEnumerable<IPaymentGateway> gateways,
        string activeProvider,
        INotificationService? notifications = null)
    {
        _db = db;
        _gateways = gateways.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
        _activeProvider = string.IsNullOrWhiteSpace(activeProvider) ? "Sandbox" : activeProvider;
        _notifications = notifications;

        if (!_gateways.ContainsKey(_activeProvider))
        {
            throw new InvalidOperationException(
                $"Payment provider '{_activeProvider}' is not registered. Known providers: {string.Join(", ", _gateways.Keys)}.");
        }
    }

    public Task<PaymentIntentDto> CreateIntentAsync(int userId, int orderId, string? idempotencyKey = null) =>
        IdempotentAsync("create-intent", userId, idempotencyKey, $"order:{orderId}", async () =>
        {
            var order = await _db.Orders.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId)
                ?? throw new ServiceException("Order not found.", 404);

            if (order.Status != OrderStatus.Pending)
            {
                throw new ServiceException($"Only a pending order can be paid (this order is {order.Status}).", 409);
            }

            // A customer who closes the card form and comes back gets the same intent, not a second one.
            var open = await _db.PaymentIntents
                .Include(i => i.Attempts).Include(i => i.Refunds)
                .FirstOrDefaultAsync(i => i.OrderId == orderId &&
                                          (i.Status == PaymentIntentStatus.RequiresPayment || i.Status == PaymentIntentStatus.Failed));

            if (open is not null && open.Amount == order.Total && open.Currency == "USD")
            {
                return PaymentIntentDto.From(open);
            }

            var now = DateTime.UtcNow;
            var intent = new PaymentIntent
            {
                PublicId = NewId("pi"),
                OrderId = order.Id,
                UserId = userId,
                Amount = order.Total,
                Currency = "USD",
                Status = PaymentIntentStatus.RequiresPayment,
                Provider = _activeProvider,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };

            _db.PaymentIntents.Add(intent);
            await _db.SaveChangesAsync();
            return PaymentIntentDto.From(intent);
        });

    public Task<PaymentIntentDto> ConfirmAsync(int userId, string intentId, string paymentToken, string? idempotencyKey = null) =>
        IdempotentAsync("confirm-intent", userId, idempotencyKey, $"intent:{intentId};token:{paymentToken}", async () =>
        {
            var intent = await LoadAsync(intentId)
                ?? throw new ServiceException("Payment intent not found.", 404);

            if (intent.UserId != userId)
            {
                throw new ServiceException("That payment belongs to another customer.", 403);
            }

            // Already captured: answer the same way again instead of charging twice.
            if (intent.Status == PaymentIntentStatus.Succeeded)
            {
                return PaymentIntentDto.From(intent);
            }

            if (intent.Status == PaymentIntentStatus.Canceled)
            {
                throw new ServiceException("This payment was cancelled. Start a new one from the order.", 409);
            }

            var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == intent.OrderId)
                ?? throw new ServiceException("Order not found.", 404);

            if (order.Status != OrderStatus.Pending)
            {
                throw new ServiceException($"Only a pending order can be paid (this order is {order.Status}).", 409);
            }

            var gateway = Gateway(intent.Provider);
            var now = DateTime.UtcNow;

            var attempt = new PaymentAttempt
            {
                PaymentIntentId = intent.Id,
                CreatedAtUtc = now,
                Status = PaymentIntentStatus.Processing,
                IdempotencyKey = idempotencyKey,
            };

            intent.Attempts.Add(attempt);

            var outcome = await gateway.ChargeAsync(new PaymentCharge(
                intent.Amount,
                intent.Currency,
                $"order-{order.Id}",
                paymentToken,
                idempotencyKey ?? NewId("key")));

            attempt.ProviderReference = outcome.ProviderReference;
            attempt.CardBrand = outcome.CardBrand;
            attempt.CardLast4 = outcome.CardLast4;
            attempt.ErrorCode = outcome.ErrorCode;
            attempt.ErrorMessage = outcome.ErrorMessage;
            attempt.Status = outcome.Succeeded
                ? PaymentIntentStatus.Succeeded
                : outcome.RequiresAction ? PaymentIntentStatus.RequiresPayment : PaymentIntentStatus.Failed;

            intent.ProviderReference = outcome.ProviderReference ?? intent.ProviderReference;
            intent.UpdatedAtUtc = now;

            if (outcome.Succeeded)
            {
                intent.Status = PaymentIntentStatus.Succeeded;
                intent.FailureCode = null;
                intent.FailureMessage = null;
                order.Status = OrderStatus.Paid;
                order.PaymentReference = outcome.ProviderReference;
            }
            else
            {
                intent.Status = PaymentIntentStatus.Failed;
                intent.FailureCode = outcome.ErrorCode;
                intent.FailureMessage = outcome.ErrorMessage;
            }

            await _db.SaveChangesAsync();

            if (!outcome.Succeeded)
            {
                throw new ServiceException(outcome.ErrorMessage ?? "The payment did not go through.", 402);
            }

            if (_notifications is not null)
            {
                await _notifications.NotifyAsync(
                    userId,
                    $"Payment received for order #{order.Id}",
                    $"Your payment of {intent.Amount:0.00} {intent.Currency} went through (reference {outcome.ProviderReference}).");
            }

            return PaymentIntentDto.From(intent);
        });

    public async Task<PaymentIntentDto> GetAsync(int userId, string intentId, bool isAdmin)
    {
        var intent = await LoadAsync(intentId)
            ?? throw new ServiceException("Payment intent not found.", 404);

        if (!isAdmin && intent.UserId != userId)
        {
            throw new ServiceException("That payment belongs to another customer.", 403);
        }

        return PaymentIntentDto.From(intent);
    }

    public async Task<PaymentIntentDto> RefundAsync(int userId, string intentId, decimal? amount, string reason, bool isAdmin)
    {
        var intent = await LoadAsync(intentId)
            ?? throw new ServiceException("Payment intent not found.", 404);

        if (!isAdmin && intent.UserId != userId)
        {
            throw new ServiceException("That payment belongs to another customer.", 403);
        }

        if (intent.Status != PaymentIntentStatus.Succeeded)
        {
            throw new ServiceException("Only a captured payment can be refunded.", 409);
        }

        var refundable = intent.Amount - intent.RefundedAmount;
        var requested = amount ?? refundable;

        if (requested <= 0m)
        {
            throw new ServiceException("A refund needs a positive amount.");
        }

        if (requested > refundable)
        {
            throw new ServiceException($"That is more than is left to refund ({refundable:0.00} {intent.Currency}).");
        }

        var gateway = Gateway(intent.Provider);
        var outcome = await gateway.RefundAsync(new PaymentRefundRequest(
            intent.ProviderReference ?? throw new ServiceException("The payment has no provider reference to refund.", 409),
            requested,
            intent.Currency,
            NewId("key")));

        var refund = new PaymentRefund
        {
            PublicId = NewId("re"),
            PaymentIntentId = intent.Id,
            Amount = requested,
            Reason = string.IsNullOrWhiteSpace(reason) ? "requested_by_customer" : reason,
            Succeeded = outcome.Succeeded,
            ProviderReference = outcome.ProviderReference,
            FailureMessage = outcome.ErrorMessage,
            CreatedAtUtc = DateTime.UtcNow,
        };

        intent.Refunds.Add(refund);
        intent.UpdatedAtUtc = refund.CreatedAtUtc;
        await _db.SaveChangesAsync();

        if (!outcome.Succeeded)
        {
            throw new ServiceException(outcome.ErrorMessage ?? "The refund was refused.", 502);
        }

        return PaymentIntentDto.From(intent);
    }

    public async Task HandleWebhookAsync(string provider, string payload, string? signatureHeader)
    {
        if (!_gateways.TryGetValue(provider, out var gateway))
        {
            throw new ServiceException($"Unknown payment provider '{provider}'.", 404);
        }

        var gatewayEvent = gateway.ReadWebhook(payload, signatureHeader, DateTimeOffset.UtcNow);

        // Providers retry deliveries: the same event must not move an order twice.
        var seen = await _db.ProcessedWebhookEvents
            .AnyAsync(e => e.Provider == gateway.Name && e.EventId == gatewayEvent.EventId);

        if (seen)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(gatewayEvent.ProviderReference))
        {
            var intent = await _db.PaymentIntents
                .Include(i => i.Attempts).Include(i => i.Refunds)
                .FirstOrDefaultAsync(i => i.ProviderReference == gatewayEvent.ProviderReference);

            if (intent is not null)
            {
                await ApplyEventAsync(intent, gatewayEvent);
            }
        }

        _db.ProcessedWebhookEvents.Add(new ProcessedWebhookEvent
        {
            EventId = gatewayEvent.EventId,
            Type = gatewayEvent.Type,
            Provider = gateway.Name,
            ReceivedAtUtc = DateTimeOffset.UtcNow.UtcDateTime,
        });

        await _db.SaveChangesAsync();
    }

    private async Task ApplyEventAsync(PaymentIntent intent, GatewayEvent gatewayEvent)
    {
        if (intent.Status == PaymentIntentStatus.Succeeded &&
            gatewayEvent.Type is "payment_intent.succeeded")
        {
            return;
        }

        intent.UpdatedAtUtc = DateTime.UtcNow;

        switch (gatewayEvent.Type)
        {
            case "payment_intent.succeeded":
            {
                var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == intent.OrderId);
                if (order is not null && order.Status == OrderStatus.Pending)
                {
                    order.Status = OrderStatus.Paid;
                    order.PaymentReference = intent.ProviderReference;
                }

                intent.Status = PaymentIntentStatus.Succeeded;
                intent.FailureCode = null;
                intent.FailureMessage = null;
                break;
            }

            case "payment_intent.payment_failed":
                if (intent.Status != PaymentIntentStatus.Succeeded)
                {
                    intent.Status = PaymentIntentStatus.Failed;
                    intent.FailureCode = "payment_failed";
                    intent.FailureMessage = gatewayEvent.FailureMessage ?? "The provider reported the payment as failed.";
                }

                break;

            default:
                // Other event types are recorded and ignored: refunds are applied through the API.
                break;
        }
    }

    private async Task<PaymentIntent?> LoadAsync(string intentId) =>
        await _db.PaymentIntents
            .Include(i => i.Attempts)
            .Include(i => i.Refunds)
            .FirstOrDefaultAsync(i => i.PublicId == intentId);

    private IPaymentGateway Gateway(string provider) =>
        _gateways.TryGetValue(provider, out var gateway)
            ? gateway
            : throw new ServiceException($"Unknown payment provider '{provider}'.", 500);

    /// <summary>
    /// Runs a payment operation under an idempotency key: the first answer is stored, a retry with
    /// the same key gets that same answer, and the same key with a different request is refused.
    /// </summary>
    private async Task<PaymentIntentDto> IdempotentAsync(
        string endpoint, int userId, string? idempotencyKey, string requestBody, Func<Task<PaymentIntentDto>> action)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return await action();
        }

        var key = idempotencyKey.Trim();
        var requestHash = Hash(requestBody);

        var stored = await _db.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == key && r.Endpoint == endpoint && r.UserId == userId);

        if (stored is not null)
        {
            if (stored.RequestHash != requestHash)
            {
                throw new ServiceException("This idempotency key was already used with a different request.", 409);
            }

            if (stored.StatusCode >= 400)
            {
                var message = JsonSerializer.Deserialize<StoredError>(stored.ResponseJson, Json)?.Error ?? "The original request failed.";
                throw new ServiceException(message, stored.StatusCode);
            }

            return JsonSerializer.Deserialize<PaymentIntentDto>(stored.ResponseJson, Json)
                   ?? throw new ServiceException("The stored answer for this idempotency key could not be read.", 500);
        }

        PaymentIntentDto dto;
        try
        {
            dto = await action();
        }
        catch (ServiceException failure)
        {
            _db.IdempotencyRecords.Add(Record(key, endpoint, userId, requestHash, failure.StatusCode,
                JsonSerializer.Serialize(new StoredError(failure.Message), Json)));
            await _db.SaveChangesAsync();
            throw;
        }

        _db.IdempotencyRecords.Add(Record(key, endpoint, userId, requestHash, 200, JsonSerializer.Serialize(dto, Json)));
        await _db.SaveChangesAsync();
        return dto;
    }

    private static IdempotencyRecord Record(string key, string endpoint, int userId, string hash, int statusCode, string body) =>
        new()
        {
            Key = key,
            Endpoint = endpoint,
            UserId = userId,
            RequestHash = hash,
            StatusCode = statusCode,
            ResponseJson = body,
            CreatedAtUtc = DateTime.UtcNow,
        };

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static string NewId(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..(prefix.Length + 25)];

    private sealed record StoredError(string Error);
}
