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

        if (query.MinRating is { } minRating)
            q = q.Where(p => _db.Reviews.Where(r => r.ProductId == p.Id).Average(r => (double?)r.Rating) >= minRating);

        var total = await q.CountAsync();
        var sort = (query.Sort ?? "name").Trim().ToLowerInvariant();
        List<Product> items;
        if (sort is "price_asc" or "price_desc")
        {
            // SQLite cannot ORDER BY a decimal column, so price sorting happens in memory (the catalogue is small).
            var all = await q.ToListAsync();
            var ordered = sort == "price_asc"
                ? all.OrderBy(p => p.Price).ThenBy(p => p.Id)
                : all.OrderByDescending(p => p.Price).ThenBy(p => p.Id);
            items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }
        else
        {
            IOrderedQueryable<Product> ordered = sort switch
            {
                "rating" => q.OrderByDescending(p => _db.Reviews.Where(r => r.ProductId == p.Id).Average(r => (double?)r.Rating) ?? 0)
                    .ThenBy(p => p.Name),
                "newest" => q.OrderByDescending(p => p.Id),
                _ => q.OrderBy(p => p.Name).ThenBy(p => p.Id),
            };
            items = await ordered.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        }

        await FillRatingsAsync(items);
        return new PagedResult<Product>(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<CategoryDto>> CategoriesAsync() =>
        (await _db.Products.AsNoTracking().GroupBy(p => p.Category).Select(g => new CategoryDto(g.Key, g.Count())).ToListAsync())
        .OrderBy(c => c.Name).ToList();

    private async Task FillRatingsAsync(List<Product> items)
    {
        var ids = items.Select(p => p.Id).ToList();
        var stats = await _db.Reviews.AsNoTracking().Where(r => ids.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new { Id = g.Key, Avg = g.Average(r => (double)r.Rating), Count = g.Count() }).ToListAsync();
        foreach (var s in stats)
        {
            var p = items.First(x => x.Id == s.Id);
            p.AverageRating = Math.Round(s.Avg, 1);
            p.ReviewCount = s.Count;
        }
    }

    public async Task<Product> GetAsync(int id)
    {
        var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id)
                      ?? throw new ServiceException("Product not found.", 404);
        await FillRatingsAsync([product]);
        return product;
    }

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
