using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ECommerce.Infrastructure.Payments;

/// <summary>
/// Verifies the signature a payment provider puts on a webhook, in the shape Stripe uses:
/// a header of "t=&lt;unix seconds&gt;,v1=&lt;hex HMAC-SHA256 of "t.payload"&gt;".
/// A timestamp older than the tolerance is refused, so a captured request cannot be replayed
/// after the fact.
/// </summary>
public static class WebhookSignature
{
    public const int DefaultToleranceSeconds = 300;

    /// <summary>Builds the header for a payload. Used by the sandbox gateway and by the tests.</summary>
    public static string Sign(string payload, string secret, DateTimeOffset timestamp)
    {
        var unix = timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return $"t={unix},v1={Compute(payload, secret, unix)}";
    }

    public static bool Verify(
        string payload,
        string? header,
        string secret,
        DateTimeOffset now,
        int toleranceSeconds = DefaultToleranceSeconds)
    {
        if (string.IsNullOrWhiteSpace(header) || string.IsNullOrEmpty(secret))
        {
            return false;
        }

        string? timestamp = null;
        var signatures = new List<string>();

        foreach (var part in header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var name = part[..separator];
            var value = part[(separator + 1)..];

            if (name == "t")
            {
                timestamp = value;
            }
            else if (name == "v1")
            {
                signatures.Add(value);
            }
        }

        if (timestamp is null || signatures.Count == 0)
        {
            return false;
        }

        if (!long.TryParse(timestamp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unix))
        {
            return false;
        }

        var age = now.ToUnixTimeSeconds() - unix;
        if (age > toleranceSeconds || age < -toleranceSeconds)
        {
            return false;
        }

        var expected = Compute(payload, secret, timestamp);
        var expectedBytes = Encoding.ASCII.GetBytes(expected);

        // Any one of the offered signatures may match: providers send several while rotating keys.
        foreach (var candidate in signatures)
        {
            var candidateBytes = Encoding.ASCII.GetBytes(candidate);
            if (candidateBytes.Length == expectedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(candidateBytes, expectedBytes))
            {
                return true;
            }
        }

        return false;
    }

    private static string Compute(string payload, string secret, string timestamp)
    {
        var signedPayload = $"{timestamp}.{payload}";
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signedPayload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
