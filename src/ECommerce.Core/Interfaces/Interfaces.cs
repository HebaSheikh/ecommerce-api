using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;

namespace ECommerce.Core.Interfaces;

/// <summary>Raised for business-rule failures; the API maps it to an HTTP status.</summary>
public class ServiceException : Exception
{
    public int StatusCode { get; }
    public ServiceException(string message, int statusCode = 400) : base(message) => StatusCode = statusCode;
}

public interface ITokenService
{
    string CreateToken(User user);
}

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    /// <summary>Exchanges a valid refresh token for a new access token and a new refresh token (rotation).</summary>
    Task<AuthResponse> RefreshAsync(string refreshToken);
    Task LogoutAsync(string refreshToken);
}

public interface IProductService
{
    Task<PagedResult<Product>> SearchAsync(ProductQuery query);
    Task<Product> GetAsync(int id);
    Task<IReadOnlyList<CategoryDto>> CategoriesAsync();
    Task<Product> CreateAsync(ProductRequest request);
    Task<Product> UpdateAsync(int id, ProductRequest request);
    Task DeleteAsync(int id);
}

public interface ICartService
{
    Task<CartDto> GetAsync(int userId);
    /// <summary>The cart as it would be priced with a coupon code (nothing is stored).</summary>
    Task<CartDto> QuoteAsync(int userId, string? couponCode);
    Task<CartDto> AddAsync(int userId, CartItemRequest request);
    Task<CartDto> SetQuantityAsync(int userId, int productId, int quantity);
    Task<CartDto> RemoveAsync(int userId, int productId);
}

public interface IOrderService
{
    Task<OrderDto> CheckoutAsync(int userId, CheckoutRequest request);
    Task<IReadOnlyList<OrderDto>> ListForUserAsync(int userId);
    Task<OrderDto> GetForUserAsync(int userId, int orderId);
    Task<IReadOnlyList<OrderDto>> ListAllAsync();
    Task<OrderDto> UpdateStatusAsync(int orderId, OrderStatus status);
    Task<AdminSummaryDto> SummaryAsync();
    Task<AnalyticsDto> AnalyticsAsync();
    Task<OrderDto> PayAsync(int userId, int orderId, string paymentToken);
}

public record PaymentResult(bool Succeeded, string? Reference, string? Error);

/// <summary>
/// Payment abstraction. The only implementation in this repository is a simulated provider
/// that moves no money; a real gateway would implement this interface.
/// </summary>
public interface IPaymentProvider
{
    string Name { get; }
    Task<PaymentResult> ChargeAsync(decimal amount, string currency, string orderReference, string paymentToken);
}
