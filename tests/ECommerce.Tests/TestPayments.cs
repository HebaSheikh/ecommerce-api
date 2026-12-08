using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using ECommerce.Infrastructure.Payments;
using ECommerce.Infrastructure.Services;

namespace ECommerce.Tests;

/// <summary>The sandbox gateway and a payment service over one test database.</summary>
internal static class TestPayments
{
    public const string WebhookSecret = "test_webhook_secret";

    public static SandboxPaymentGateway Gateway() => new(WebhookSecret);

    public static PaymentService Service(ECommerceDbContext db, INotificationService? notifications = null) =>
        new(db, new IPaymentGateway[] { new SandboxPaymentGateway(WebhookSecret) }, "Sandbox", notifications);
}
