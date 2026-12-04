using ECommerce.Core.Dtos;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Services;

namespace ECommerce.Tests;

public class ProductServiceTests
{
    private static async Task<ProductService> SeededAsync(TestDb db)
    {
        var service = new ProductService(db.Context);
        await service.CreateAsync(new ProductRequest("Red Mug", "Ceramic mug", "Kitchen", 8m, 10));
        await service.CreateAsync(new ProductRequest("Blue Mug", "Enamel mug", "Kitchen", 12m, 10));
        await service.CreateAsync(new ProductRequest("Desk Lamp", "LED lamp", "Office", 30m, 3));
        return service;
    }

    [Fact]
    public async Task Search_FiltersByTextCategoryAndPrice()
    {
        using var db = new TestDb();
        var service = await SeededAsync(db);

        var mugs = await service.SearchAsync(new ProductQuery("mug", null, null, null));
        Assert.Equal(2, mugs.TotalCount);

        var cheapKitchen = await service.SearchAsync(new ProductQuery(null, "kitchen", null, 10m));
        Assert.Single(cheapKitchen.Items);
        Assert.Equal("Red Mug", cheapKitchen.Items[0].Name);
    }

    [Fact]
    public async Task Search_PagesResults()
    {
        using var db = new TestDb();
        var service = await SeededAsync(db);

        var page2 = await service.SearchAsync(new ProductQuery(null, null, null, null, Page: 2, PageSize: 2));
        Assert.Equal(3, page2.TotalCount);
        Assert.Single(page2.Items);
    }

    [Fact]
    public async Task Get_UnknownProduct_Throws404()
    {
        using var db = new TestDb();
        var service = new ProductService(db.Context);

        var ex = await Assert.ThrowsAsync<ServiceException>(() => service.GetAsync(999));
        Assert.Equal(404, ex.StatusCode);
    }
}
