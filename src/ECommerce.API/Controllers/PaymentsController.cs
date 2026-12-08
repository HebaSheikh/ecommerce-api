using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

/// <summary>
/// The payment lifecycle. A client asks for an intent for an order, hands a card token to it, and
/// reads the result; the provider confirms the outcome on the webhook endpoint. Every write
/// accepts an Idempotency-Key header, so a retried request is answered instead of charged twice.
/// </summary>
[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private const string IdempotencyHeader = "Idempotency-Key";

    private readonly IPaymentService _payments;

    public PaymentsController(IPaymentService payments) => _payments = payments;

    /// <summary>Creates (or returns the open) payment intent for one of the caller's orders.</summary>
    [HttpPost("intents")]
    [Authorize]
    public async Task<ActionResult<PaymentIntentDto>> CreateIntent(CreateIntentRequest request) =>
        Ok(await _payments.CreateIntentAsync(
            this.CurrentUserId(),
            request.OrderId,
            Request.Headers[IdempotencyHeader].FirstOrDefault()));

    /// <summary>Attempts the card on an intent. Declines answer 402 and leave the order unpaid.</summary>
    [HttpPost("intents/{id}/confirm")]
    [Authorize]
    public async Task<ActionResult<PaymentIntentDto>> Confirm(string id, ConfirmIntentRequest request) =>
        Ok(await _payments.ConfirmAsync(
            this.CurrentUserId(),
            id,
            request.PaymentToken,
            Request.Headers[IdempotencyHeader].FirstOrDefault()));

    [HttpGet("intents/{id}")]
    [Authorize]
    public async Task<ActionResult<PaymentIntentDto>> Get(string id) =>
        Ok(await _payments.GetAsync(this.CurrentUserId(), id, User.IsInRole(Roles.Admin)));

    /// <summary>Refunds a captured payment, in full or in part. Admins may refund anyone's payment.</summary>
    [HttpPost("intents/{id}/refunds")]
    [Authorize]
    public async Task<ActionResult<PaymentIntentDto>> Refund(string id, RefundRequest request) =>
        Ok(await _payments.RefundAsync(
            this.CurrentUserId(),
            id,
            request.Amount,
            request.Reason,
            User.IsInRole(Roles.Admin)));

    /// <summary>
    /// The provider's webhook. Anonymous by design: the signature is what proves the caller, and a
    /// request with a missing, wrong or stale signature is refused with 400 before anything changes.
    /// </summary>
    [HttpPost("/api/webhooks/payments/{provider}")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook(string provider)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync();

        var signature = Request.Headers["Stripe-Signature"].FirstOrDefault()
                        ?? Request.Headers["X-Webhook-Signature"].FirstOrDefault();

        await _payments.HandleWebhookAsync(provider, payload, signature);
        return Ok(new { received = true });
    }
}
