namespace ECommerce.Infrastructure.Services;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "ECommerce.API";
    public string Audience { get; set; } = "ECommerce.Clients";
    /// <summary>Signing key, at least 32 characters. Supply it through configuration or environment, never commit a real one.</summary>
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}
