using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Services;

public class CartService : ICartService
{
    private readonly ECommerceDbContext _db;

    public CartService(ECommerceDbContext db) => _db = db;

    public async Task<CartDto> GetAsync(int userId)
    {
        var items = await _db.CartItems.AsNoTracking()
            .Include(c => c.Product).Where(c => c.UserId == userId).OrderBy(c => c.Id).ToListAsync();

        var lines = items.Select(c => new CartLineDto(
            c.ProductId, c.Product!.Name, c.Product.Price, c.Quantity, c.Product.Price * c.Quantity)).ToList();

        return new CartDto(lines, lines.Sum(l => l.LineTotal));
    }

    public async Task<CartDto> AddAsync(int userId, CartItemRequest request)
    {
        var product = await _db.Products.FindAsync(request.ProductId)
                      ?? throw new ServiceException("Product not found.", 404);

        var existing = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == request.ProductId);
        var newQuantity = (existing?.Quantity ?? 0) + request.Quantity;
        if (newQuantity > product.Stock)
            throw new ServiceException($"Only {product.Stock} in stock.", 409);

        if (existing is null)
            _db.CartItems.Add(new CartItem { UserId = userId, ProductId = request.ProductId, Quantity = newQuantity });
        else
            existing.Quantity = newQuantity;

        await _db.SaveChangesAsync();
        return await GetAsync(userId);
    }

    public async Task<CartDto> SetQuantityAsync(int userId, int productId, int quantity)
    {
        if (quantity <= 0) return await RemoveAsync(userId, productId);

        var item = await _db.CartItems.Include(c => c.Product)
                       .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId)
                   ?? throw new ServiceException("Item is not in the cart.", 404);

        if (quantity > item.Product!.Stock)
            throw new ServiceException($"Only {item.Product.Stock} in stock.", 409);

        item.Quantity = quantity;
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
