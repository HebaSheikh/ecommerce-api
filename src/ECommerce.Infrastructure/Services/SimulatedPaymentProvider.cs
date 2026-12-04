using ECommerce.Core.Interfaces;

namespace ECommerce.Infrastructure.Services;

/// <summary>
/// SIMULATED payment provider for development and demos. It never contacts a payment network and moves no
/// money. The token "tok_decline" is declined; every other non-empty token succeeds.
/// </summary>
public class SimulatedPaymentProvider : IPaymentProvider
{
    public const string DeclineToken = "tok_decline";
    public string Name => "Simulated";

    public Task<PaymentResult> ChargeAsync(decimal amount, string currency, string orderReference, string paymentToken)
    {
        if (amount <= 0 || string.IsNullOrWhiteSpace(paymentToken))
            return Task.FromResult(new PaymentResult(false, null, "Invalid payment request."));
        if (paymentToken == DeclineToken)
            return Task.FromResult(new PaymentResult(false, null, "Card declined (simulated)."));
        return Task.FromResult(new PaymentResult(true, $"sim_{Guid.NewGuid():N}", null));
    }
}
