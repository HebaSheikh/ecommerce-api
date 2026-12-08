using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Services;

namespace ECommerce.Tests;

public class CartAndOrderServiceTests
{
    private static async Task<(TestDb db, int userId, Product product)> ArrangeAsync(int stock = 5)
    {
        var db = new TestDb();
        var user = new User { Email = "buyer@example.com", FullName = "Buyer" };
        var product = new Product { Name = "Notebook", Category = "Office", Price = 4.50m, Stock = stock };
        db.Context.AddRange(user, product);
        await db.Context.SaveChangesAsync();
        return (db, user.Id, product);
    }

    [Fact]
    public async Task AddToCart_AccumulatesQuantityAndTotals()
    {
        var (db, userId, product) = await ArrangeAsync();
        using var _ = db;
        var cart = new CartService(db.Context);

        await cart.AddAsync(userId, new CartItemRequest(product.Id, 2));
        var result = await cart.AddAsync(userId, new CartItemRequest(product.Id, 1));

        Assert.Single(result.Lines);
        Assert.Equal(3, result.Lines[0].Quantity);
        Assert.Equal(13.50m, result.Total);
    }

    [Fact]
    public async Task AddToCart_BeyondStock_Throws409()
    {
        var (db, userId, product) = await ArrangeAsync(stock: 2);
        using var _ = db;
        var cart = new CartService(db.Context);

        var ex = await Assert.ThrowsAsync<ServiceException>(() => cart.AddAsync(userId, new CartItemRequest(product.Id, 3)));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Checkout_CreatesOrderReducesStockAndClearsCart()
    {
        var (db, userId, product) = await ArrangeAsync();
        using var _ = db;
        var cart = new CartService(db.Context);
        var orders = new OrderService(db.Context, TestPayments.Service(db.Context));
        await cart.AddAsync(userId, new CartItemRequest(product.Id, 2));

        var order = await orders.CheckoutAsync(userId, new CheckoutRequest("1 Main St"));

        Assert.Equal(9.00m, order.Total);
        Assert.Equal("Pending", order.Status);
        Assert.Empty((await cart.GetAsync(userId)).Lines);
        Assert.Equal(3, db.Context.Products.Single().Stock);
    }

    [Fact]
    public async Task Checkout_WithEmptyCart_Throws()
    {
        var (db, userId, _) = await ArrangeAsync();
        using var _d = db;
        var orders = new OrderService(db.Context, TestPayments.Service(db.Context));

        await Assert.ThrowsAsync<ServiceException>(() => orders.CheckoutAsync(userId, new CheckoutRequest("addr")));
    }

    [Fact]
    public async Task CancellingOrder_RestoresStock_AndCannotBeChangedAgain()
    {
        var (db, userId, product) = await ArrangeAsync();
        using var _ = db;
        var cart = new CartService(db.Context);
        var orders = new OrderService(db.Context, TestPayments.Service(db.Context));
        await cart.AddAsync(userId, new CartItemRequest(product.Id, 2));
        var order = await orders.CheckoutAsync(userId, new CheckoutRequest("addr"));

        await orders.UpdateStatusAsync(order.Id, OrderStatus.Cancelled);

        Assert.Equal(5, db.Context.Products.Single().Stock);
        await Assert.ThrowsAsync<ServiceException>(() => orders.UpdateStatusAsync(order.Id, OrderStatus.Shipped));
    }

    [Fact]
    public async Task OrderHistory_IsScopedToTheOwner()
    {
        var (db, userId, product) = await ArrangeAsync();
        using var _ = db;
        var cart = new CartService(db.Context);
        var orders = new OrderService(db.Context, TestPayments.Service(db.Context));
        await cart.AddAsync(userId, new CartItemRequest(product.Id, 1));
        var order = await orders.CheckoutAsync(userId, new CheckoutRequest("addr"));

        var ex = await Assert.ThrowsAsync<ServiceException>(() => orders.GetForUserAsync(userId + 1, order.Id));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Summary_ExcludesCancelledOrdersFromRevenue()
    {
        var (db, userId, product) = await ArrangeAsync();
        using var _ = db;
        var cart = new CartService(db.Context);
        var orders = new OrderService(db.Context, TestPayments.Service(db.Context));
        await cart.AddAsync(userId, new CartItemRequest(product.Id, 1));
        var kept = await orders.CheckoutAsync(userId, new CheckoutRequest("addr"));
        await cart.AddAsync(userId, new CartItemRequest(product.Id, 2));
        var cancelled = await orders.CheckoutAsync(userId, new CheckoutRequest("addr"));
        await orders.UpdateStatusAsync(cancelled.Id, OrderStatus.Cancelled);

        var summary = await orders.SummaryAsync();

        Assert.Equal(2, summary.OrderCount);
        Assert.Equal(kept.Total, summary.Revenue);
    }
}
