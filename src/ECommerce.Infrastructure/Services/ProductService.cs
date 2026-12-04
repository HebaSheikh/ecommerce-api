using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Services;

public class ProductService : IProductService
{
    private const int MaxPageSize = 100;
    private readonly ECommerceDbContext _db;

    public ProductService(ECommerceDbContext db) => _db = db;

    public async Task<PagedResult<Product>> SearchAsync(ProductQuery query)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

        IQueryable<Product> q = _db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(p => p.Name.ToLower().Contains(term) || p.Description.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim().ToLower();
            q = q.Where(p => p.Category.ToLower() == category);
        }
        if (query.MinPrice is { } min) q = q.Where(p => p.Price >= min);
        if (query.MaxPrice is { } max) q = q.Where(p => p.Price <= max);

        var total = await q.CountAsync();
        var items = await q.OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<Product>(items, page, pageSize, total);
    }

    public async Task<Product> GetAsync(int id) =>
        await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id)
        ?? throw new ServiceException("Product not found.", 404);

    public async Task<Product> CreateAsync(ProductRequest request)
    {
        var product = new Product();
        Apply(product, request);
        _db.Products.Add(product);
        await _db.SaveChangesAsync();
        return product;
    }

    public async Task<Product> UpdateAsync(int id, ProductRequest request)
    {
        var product = await _db.Products.FindAsync(id) ?? throw new ServiceException("Product not found.", 404);
        Apply(product, request);
        await _db.SaveChangesAsync();
        return product;
    }

    public async Task DeleteAsync(int id)
    {
        var product = await _db.Products.FindAsync(id) ?? throw new ServiceException("Product not found.", 404);
        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
    }

    private static void Apply(Product product, ProductRequest r)
    {
        product.Name = r.Name.Trim();
        product.Description = r.Description?.Trim() ?? string.Empty;
        product.Category = r.Category.Trim();
        product.Price = r.Price;
        product.Stock = r.Stock;
    }
}
