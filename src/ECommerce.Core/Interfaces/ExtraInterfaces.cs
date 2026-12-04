using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;

namespace ECommerce.Core.Interfaces;

public interface IReviewService
{
    Task<ReviewListDto> ListAsync(int productId, int? currentUserId);
    Task<ReviewDto> UpsertAsync(int userId, int productId, ReviewRequest request);
    Task DeleteAsync(int userId, int productId);
}

public interface IWishlistService
{
    Task<IReadOnlyList<Product>> ListAsync(int userId);
    Task AddAsync(int userId, int productId);
    Task RemoveAsync(int userId, int productId);
}

public interface IAddressService
{
    Task<IReadOnlyList<AddressDto>> ListAsync(int userId);
    Task<AddressDto> CreateAsync(int userId, AddressRequest request);
    Task<AddressDto> UpdateAsync(int userId, int id, AddressRequest request);
    Task DeleteAsync(int userId, int id);
}

/// <summary>Simulated email notifications: stored and logged, never sent.</summary>
public interface INotificationService
{
    Task NotifyAsync(int userId, string subject, string body);
    Task<IReadOnlyList<NotificationDto>> ListAsync(int userId);
}
