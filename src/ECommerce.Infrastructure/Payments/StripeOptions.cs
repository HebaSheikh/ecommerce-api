namespace ECommerce.Infrastructure.Payments;

/// <summary>
/// Settings for the Stripe gateway. Nothing here has a default: without a secret key the gateway
/// refuses to charge, and the app falls back to the sandbox, so the repository can never
/// accidentally take a real payment.
/// </summary>
public sealed class StripeOptions
{
    public const string SectionName = "Payments:Stripe";

    /// <summary>Secret key (sk_test_... or sk_live_...). Comes from user secrets or environment variables.</summary>
    public string? SecretKey { get; set; }

    /// <summary>The endpoint secret shown for the webhook endpoint in the Stripe dashboard (whsec_...).</summary>
    public string? WebhookSecret { get; set; }

    public string ApiBase { get; set; } = "https://api.stripe.com";

    /// <summary>The API version to pin, so a provider-side change cannot alter the response shape unannounced.</summary>
    public string ApiVersion { get; set; } = "2024-06-20";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(SecretKey) && !string.IsNullOrWhiteSpace(WebhookSecret);
}
