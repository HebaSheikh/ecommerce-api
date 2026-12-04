using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ECommerce.Infrastructure.Services;

public class ReviewService : IReviewService
{
    private readonly ECommerceDbContext _db;
    public ReviewService(ECommerceDbContext db) => _db = db;

    public async Task<ReviewListDto> ListAsync(int productId, int? currentUserId)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == productId)) throw new ServiceException("Product not found.", 404);
        var reviews = await _db.Reviews.AsNoTracking().Where(r => r.ProductId == productId)
            .OrderByDescending(r => r.CreatedAtUtc).ToListAsync();
        var buyers = await _db.OrderItems.AsNoTracking()
            .Where(i => i.ProductId == productId)
            .Join(_db.Orders.Where(o => o.Status != OrderStatus.Cancelled), i => i.OrderId, o => o.Id, (i, o) => o.UserId)
            .Distinct().ToListAsync();
        var dtos = reviews.Select(r => new ReviewDto(r.Id, r.ProductId, r.AuthorName, r.Rating, r.Comment,
            r.CreatedAtUtc, buyers.Contains(r.UserId), currentUserId == r.UserId)).ToList();
        return new ReviewListDto(dtos, dtos.Count == 0 ? 0 : Math.Round(dtos.Average(r => r.Rating), 1), dtos.Count);
    }

    public async Task<ReviewDto> UpsertAsync(int userId, int productId, ReviewRequest request)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == productId)) throw new ServiceException("Product not found.", 404);
        var user = await _db.Users.FindAsync(userId) ?? throw new ServiceException("User not found.", 404);
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.ProductId == productId && r.UserId == userId);
        if (review is null)
        {
            review = new Review { ProductId = productId, UserId = userId };
            _db.Reviews.Add(review);
        }
        review.AuthorName = user.FullName;
        review.Rating = request.Rating;
        review.Comment = request.Comment.Trim();
        review.CreatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        var list = await ListAsync(productId, userId);
        return list.Reviews.First(r => r.Mine);
    }

    public async Task DeleteAsync(int userId, int productId)
    {
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.ProductId == productId && r.UserId == userId)
                     ?? throw new ServiceException("You have not reviewed this product.", 404);
        _db.Reviews.Remove(review);
        await _db.SaveChangesAsync();
    }
}

public class WishlistService : IWishlistService
{
    private readonly ECommerceDbContext _db;
    public WishlistService(ECommerceDbContext db) => _db = db;

    public async Task<IReadOnlyList<Product>> ListAsync(int userId) =>
        await _db.WishlistItems.AsNoTracking().Where(w => w.UserId == userId)
            .Join(_db.Products, w => w.ProductId, p => p.Id, (w, p) => new { w.AddedAtUtc, p })
            .OrderByDescending(x => x.AddedAtUtc).Select(x => x.p).ToListAsync();

    public async Task AddAsync(int userId, int productId)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == productId)) throw new ServiceException("Product not found.", 404);
        if (await _db.WishlistItems.AnyAsync(w => w.UserId == userId && w.ProductId == productId)) return;
        _db.WishlistItems.Add(new WishlistItem { UserId = userId, ProductId = productId, AddedAtUtc = DateTime.UtcNow });
        await _db.SaveChangesAsync();
    }

    public async Task RemoveAsync(int userId, int productId)
    {
        var item = await _db.WishlistItems.FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);
        if (item is null) return;
        _db.WishlistItems.Remove(item);
        await _db.SaveChangesAsync();
    }
}

public class AddressService : IAddressService
{
    private readonly ECommerceDbContext _db;
    public AddressService(ECommerceDbContext db) => _db = db;

    private static AddressDto ToDto(Address a) => new(a.Id, a.Label, a.Line1, a.City, a.Country, a.IsDefault);

    public async Task<IReadOnlyList<AddressDto>> ListAsync(int userId) =>
        (await _db.Addresses.AsNoTracking().Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault).ThenBy(a => a.Id).ToListAsync()).Select(ToDto).ToList();

    public async Task<AddressDto> CreateAsync(int userId, AddressRequest request)
    {
        var first = !await _db.Addresses.AnyAsync(a => a.UserId == userId);
        var address = new Address { UserId = userId };
        Apply(address, request);
        address.IsDefault = request.IsDefault || first;
        if (address.IsDefault) await ClearDefaultAsync(userId, null);
        _db.Addresses.Add(address);
        await _db.SaveChangesAsync();
        return ToDto(address);
    }

    public async Task<AddressDto> UpdateAsync(int userId, int id, AddressRequest request)
    {
        var address = await Find(userId, id);
        Apply(address, request);
        if (request.IsDefault) { await ClearDefaultAsync(userId, id); address.IsDefault = true; }
        await _db.SaveChangesAsync();
        return ToDto(address);
    }

    public async Task DeleteAsync(int userId, int id)
    {
        var address = await Find(userId, id);
        _db.Addresses.Remove(address);
        await _db.SaveChangesAsync();
        if (address.IsDefault)
        {
            var next = await _db.Addresses.Where(a => a.UserId == userId).OrderBy(a => a.Id).FirstOrDefaultAsync();
            if (next is not null) { next.IsDefault = true; await _db.SaveChangesAsync(); }
        }
    }

    private async Task<Address> Find(int userId, int id) =>
        await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId)
        ?? throw new ServiceException("Address not found.", 404);

    private static void Apply(Address a, AddressRequest r)
    {
        a.Label = r.Label.Trim(); a.Line1 = r.Line1.Trim(); a.City = r.City.Trim(); a.Country = r.Country.Trim();
    }

    private async Task ClearDefaultAsync(int userId, int? except)
    {
        foreach (var a in await _db.Addresses.Where(a => a.UserId == userId && a.IsDefault && a.Id != except).ToListAsync())
            a.IsDefault = false;
    }
}

public class NotificationService : INotificationService
{
    private readonly ECommerceDbContext _db;
    private readonly ILogger<NotificationService> _logger;
    private readonly IEmailSender? _email;

    public NotificationService(ECommerceDbContext db, ILogger<NotificationService> logger, IEmailSender? email = null)
    {
        _db = db;
        _logger = logger;
        _email = email;
    }

    /// <summary>Stores the notification and hands it to the configured email transport (the file transport by default; nothing is emailed to real people).</summary>
    public async Task NotifyAsync(int userId, string subject, string body)
    {
        _db.Notifications.Add(new Notification { UserId = userId, Subject = subject, Body = body, CreatedAtUtc = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        if (_email is not null)
        {
            var toEmail = await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync();
            if (toEmail is not null)
                await _email.SendAsync(toEmail, subject, body);
        }
        _logger.LogInformation("Notification for user {UserId}: {Subject}", userId, subject);
    }

    public async Task<IReadOnlyList<NotificationDto>> ListAsync(int userId) =>
        (await _db.Notifications.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.Id).Take(50).ToListAsync())
        .Select(n => new NotificationDto(n.Id, n.Subject, n.Body, n.CreatedAtUtc)).ToList();
}
