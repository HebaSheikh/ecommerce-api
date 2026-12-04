using System.ComponentModel.DataAnnotations;
using ECommerce.Core.Entities;

namespace ECommerce.Core.Dtos;

public record RegisterRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    [Required] string FullName);

public record LoginRequest([Required] string Email, [Required] string Password);

public record AuthResponse(string Token, string Email, string Role, string RefreshToken = "");

public record RefreshRequest([Required] string RefreshToken);

public record PayRequest([Required] string PaymentToken);

public record ProductRequest(
    [Required, StringLength(200)] string Name,
    string Description,
    [Required] string Category,
    [Range(0.01, 1_000_000)] decimal Price,
    [Range(0, 1_000_000)] int Stock);

public record ProductQuery(string? Search, string? Category, decimal? MinPrice, decimal? MaxPrice, int Page = 1, int PageSize = 20, double? MinRating = null, string? Sort = null);

public record CategoryDto(string Name, int Count);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public record CartItemRequest([Range(1, int.MaxValue)] int ProductId, [Range(1, 1000)] int Quantity);

public record CartLineDto(int ProductId, string Name, decimal UnitPrice, int Quantity, decimal LineTotal);

public record CartDto(IReadOnlyList<CartLineDto> Lines, decimal Total, DateTime? ReservedUntilUtc = null, decimal Discount = 0, string? CouponCode = null);

public record QuoteRequest(string? CouponCode = null);

public record CheckoutRequest(string? ShippingAddress = null, int? AddressId = null, string? CouponCode = null);

public record OrderItemDto(int ProductId, string ProductName, decimal UnitPrice, int Quantity);

public record OrderDto(int Id, DateTime CreatedAtUtc, string Status, decimal Total, string ShippingAddress, IReadOnlyList<OrderItemDto> Items, string? PaymentReference = null, decimal Subtotal = 0, decimal Discount = 0, IReadOnlyList<TrackingStepDto>? Timeline = null);

/// <summary>One step of the order tracking timeline. AtUtc is only known for the "Order placed" step.</summary>
public record TrackingStepDto(string Step, bool Reached, DateTime? AtUtc);

public record UpdateOrderStatusRequest(OrderStatus Status);

public record AdminSummaryDto(int ProductCount, int OrderCount, decimal Revenue, int LowStockProducts);

public record DayPointDto(string Date, decimal Revenue, int Orders);
public record TopProductDto(string Name, int Units, decimal Revenue);
public record StatusCountDto(string Status, int Count);
public record AnalyticsDto(IReadOnlyList<DayPointDto> RevenueByDay, IReadOnlyList<TopProductDto> TopProducts, IReadOnlyList<StatusCountDto> OrdersByStatus);
