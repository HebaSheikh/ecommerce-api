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
}

public interface IProductService
{
    Task<PagedResult<Product>> SearchAsync(ProductQuery query);
    Task<Product> GetAsync(int id);
    Task<Product> CreateAsync(ProductRequest request);
    Task<Product> UpdateAsync(int id, ProductRequest request);
    Task DeleteAsync(int id);
}

public interface ICartService
{
    Task<CartDto> GetAsync(int userId);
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
}
