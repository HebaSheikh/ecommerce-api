using ECommerce.Core;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Services;

public class CartService : ICartService
{
    private readonly ECommerceDbContext _db;

    /// <summary>How long a cart line holds its stock for the customer.</summary>
    public static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(30);

    public CartService(ECommerceDbContext db) => _db = db;

    /// <summary>Units of a product held in other customers' carts right now.</summary>
    public static async Task<int> HeldByOthersAsync(ECommerceDbContext db, int productId, int userId)
    {
        var now = DateTime.UtcNow;
        return await db.CartItems.Where(c => c.ProductId == productId && c.UserId != userId && c.ReservedUntilUtc > now)
            .SumAsync(c => (int?)c.Quantity) ?? 0;
    }

    public async Task<CartDto> GetAsync(int userId)
    {
        var items = await _db.CartItems.AsNoTracking()
            .Include(c => c.Product).Where(c => c.UserId == userId).OrderBy(c => c.Id).ToListAsync();

        var lines = items.Select(c => new CartLineDto(
            c.ProductId, c.Product!.Name, c.Product.Price, c.Quantity, c.Product.Price * c.Quantity)).ToList();

        var until = items.Count == 0 ? (DateTime?)null : items.Max(c => c.ReservedUntilUtc);
        return new CartDto(lines, lines.Sum(l => l.LineTotal), until);
    }

    public async Task<CartDto> QuoteAsync(int userId, string? couponCode)
    {
        var cart = await GetAsync(userId);
        if (string.IsNullOrWhiteSpace(couponCode) || cart.Lines.Count == 0) return cart;
        var discount = Coupons.Discount(couponCode, cart.Total);
        return cart with { Total = cart.Total - discount, Discount = discount, CouponCode = Coupons.Normalize(couponCode) };
    }

    public async Task<CartDto> AddAsync(int userId, CartItemRequest request)
    {
        var product = await _db.Products.FindAsync(request.ProductId)
                      ?? throw new ServiceException("Product not found.", 404);

        var existing = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == request.ProductId);
        var newQuantity = (existing?.Quantity ?? 0) + request.Quantity;
        var available = product.Stock - await HeldByOthersAsync(_db, product.Id, userId);
        if (newQuantity > available)
            throw new ServiceException(available <= 0 ? "Sold out right now (other customers are holding the remaining stock in their carts)." : $"Only {available} available right now.", 409);

        var until = DateTime.UtcNow + HoldDuration;
        if (existing is null)
            _db.CartItems.Add(new CartItem { UserId = userId, ProductId = request.ProductId, Quantity = newQuantity, ReservedUntilUtc = until });
        else
        {
            existing.Quantity = newQuantity;
            existing.ReservedUntilUtc = until;
        }

        await _db.SaveChangesAsync();
        return await GetAsync(userId);
    }

    public async Task<CartDto> SetQuantityAsync(int userId, int productId, int quantity)
    {
        if (quantity <= 0) return await RemoveAsync(userId, productId);

        var item = await _db.CartItems.Include(c => c.Product)
                       .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId)
                   ?? throw new ServiceException("Item is not in the cart.", 404);

        var available = item.Product!.Stock - await HeldByOthersAsync(_db, item.ProductId, userId);
        if (quantity > available)
            throw new ServiceException($"Only {Math.Max(available, 0)} available right now.", 409);

        item.Quantity = quantity;
        item.ReservedUntilUtc = DateTime.UtcNow + HoldDuration;
        await _db.SaveChangesAsync();
        return await GetAsync(userId);
    }

    public async Task<CartDto> RemoveAsync(int userId, int productId)
    {
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);
        if (item is not null)
        {
            _db.CartItems.Remove(item);
            await _db.SaveChangesAsync();
        }
        return await GetAsync(userId);
    }
}
