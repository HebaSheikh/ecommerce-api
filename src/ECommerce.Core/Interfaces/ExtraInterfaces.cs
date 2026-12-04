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

/// <summary>
/// How "email" leaves the system. The default file transport writes .eml files to a local outbox
/// (no email is ever sent); an SMTP transport is available for a server you configure yourself.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string body);
}

/// <summary>Backing store for the fixed-window rate limiter. The database store is the default; a Redis store is provided.</summary>
public interface IRateLimitStore
{
    /// <summary>Increments and returns the counter for the key in the given window.</summary>
    Task<long> IncrementAsync(string key, long windowStart);
    /// <summary>Removes counters from old windows.</summary>
    Task PruneAsync(long olderThanWindow);
}
