using ECommerce.Core.Interfaces;

namespace ECommerce.Core;

/// <summary>
/// Demo coupon codes, defined in code so no database change is needed. A real shop would keep
/// coupons in the database with expiry dates and usage limits.
/// </summary>
public static class Coupons
{
    public record Coupon(string Code, string Description, decimal Percent, decimal Amount, decimal MinSubtotal);

    public static readonly IReadOnlyList<Coupon> All =
    [
        new("WELCOME10", "10% off your order", 10m, 0m, 0m),
        new("TECH15", "15% off orders of $50 or more", 15m, 0m, 50m),
        new("SAVE20", "$20 off orders of $100 or more", 0m, 20m, 100m),
    ];

    /// <summary>Returns the discount for a subtotal, or throws a 400 ServiceException for a bad or ineligible code.</summary>
    public static decimal Discount(string code, decimal subtotal)
    {
        var coupon = All.FirstOrDefault(c => string.Equals(c.Code, code.Trim(), StringComparison.OrdinalIgnoreCase))
                     ?? throw new ServiceException("That coupon code is not valid.");
        if (subtotal < coupon.MinSubtotal)
            throw new ServiceException($"{coupon.Code} needs a subtotal of at least {coupon.MinSubtotal:0.00} USD.");
        var discount = coupon.Percent > 0 ? Math.Round(subtotal * coupon.Percent / 100m, 2) : coupon.Amount;
        return Math.Min(discount, subtotal);
    }

    public static string Normalize(string code) => All.First(c => string.Equals(c.Code, code.Trim(), StringComparison.OrdinalIgnoreCase)).Code;
}
