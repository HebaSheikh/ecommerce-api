using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;

namespace ECommerce.Tests;

public class Round5Tests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public Round5Tests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> CustomerAsync(string email)
    {
        var r = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Passw0rd!", "Cust " + email));
        var auth = (await r.Content.ReadFromJsonAsync<AuthResponse>())!;
        var c = _factory.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return c;
    }

    private async Task<HttpClient> AdminAsync()
    {
        var admin = _factory.CreateClient();
        var token = (await (await admin.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@test.local", "Admin#Test123"))).Content.ReadFromJsonAsync<AuthResponse>())!.Token;
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return admin;
    }

    private Task<PagedResult<Product>> ListAsync(string query) =>
        _factory.CreateClient().GetFromJsonAsync<PagedResult<Product>>("/api/products?" + query)!;

    [Fact]
    public async Task Catalogue_HasCategoriesWithCounts()
    {
        var cats = await _factory.CreateClient().GetFromJsonAsync<List<CategoryDto>>("/api/products/categories");
        Assert.Contains(cats!, c => c.Name == "Audio" && c.Count >= 5);
        Assert.Contains(cats!, c => c.Name == "Accessories");
        Assert.Equal((await ListAsync("pageSize=100")).TotalCount, cats!.Sum(c => c.Count));
    }

    [Fact]
    public async Task Products_FilterByCategoryAndPrice_SortAndPage()
    {
        var audio = await ListAsync("category=Audio&pageSize=100");
        Assert.All(audio.Items, p => Assert.Equal("Audio", p.Category));

        var cheap = await ListAsync("category=Audio&maxPrice=60&pageSize=100");
        Assert.NotEmpty(cheap.Items);
        Assert.All(cheap.Items, p => Assert.True(p.Price <= 60m));

        var asc = (await ListAsync("sort=price_asc&pageSize=100")).Items.Select(p => p.Price).ToList();
        Assert.Equal(asc.OrderBy(x => x), asc);
        var desc = (await ListAsync("sort=price_desc&pageSize=100")).Items.Select(p => p.Price).ToList();
        Assert.Equal(desc.OrderByDescending(x => x), desc);

        var page1 = await ListAsync("sort=price_asc&pageSize=5&page=1");
        var page2 = await ListAsync("sort=price_asc&pageSize=5&page=2");
        Assert.Equal(5, page1.Items.Count);
        Assert.True(page1.Items.Max(p => p.Price) <= page2.Items.Min(p => p.Price));
        Assert.True(page1.TotalCount > 10);
    }

    [Fact]
    public async Task Products_RatingFilterAndSort_UseReviews()
    {
        var chair = (await ListAsync("search=office chair")).Items.Single();
        var fan = await CustomerAsync("rating-fan@example.com");
        Assert.True((await fan.PutAsJsonAsync($"/api/products/{chair.Id}/reviews", new { rating = 5, comment = "Comfortable" })).IsSuccessStatusCode);

        var good = await ListAsync("minRating=4&pageSize=100");
        Assert.Contains(good.Items, p => p.Id == chair.Id && p.AverageRating == 5 && p.ReviewCount == 1);
        Assert.All(good.Items, p => Assert.True(p.AverageRating >= 4));

        var top = await ListAsync("sort=rating&pageSize=1");
        Assert.Equal(chair.Id, top.Items.Single().Id);
    }

    [Fact]
    public async Task Cart_QuoteAppliesCoupons_AndRejectsBadOnes()
    {
        var c = await CustomerAsync("coupon@example.com");
        var monitor = (await ListAsync("search=monitor")).Items.Single();
        await c.PostAsJsonAsync("/api/cart/items", new CartItemRequest(monitor.Id, 1)); // 249.00

        var ten = (await (await c.PostAsJsonAsync("/api/cart/quote", new QuoteRequest("welcome10"))).Content.ReadFromJsonAsync<CartDto>())!;
        Assert.Equal(24.90m, ten.Discount);
        Assert.Equal(224.10m, ten.Total);
        Assert.Equal("WELCOME10", ten.CouponCode);

        var twenty = (await (await c.PostAsJsonAsync("/api/cart/quote", new QuoteRequest("SAVE20"))).Content.ReadFromJsonAsync<CartDto>())!;
        Assert.Equal(229.00m, twenty.Total);

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/cart/quote", new QuoteRequest("NOPE"))).StatusCode);

        // The plain cart is unchanged: a quote stores nothing.
        Assert.Equal(249.00m, (await c.GetFromJsonAsync<CartDto>("/api/cart"))!.Total);
    }

    [Fact]
    public async Task Coupon_MinimumSubtotalIsEnforced()
    {
        var c = await CustomerAsync("coupon-min@example.com");
        var lamp = (await ListAsync("search=desk lamp")).Items.Single(); // 24.90
        await c.PostAsJsonAsync("/api/cart/items", new CartItemRequest(lamp.Id, 1));
        var r = await c.PostAsJsonAsync("/api/cart/quote", new QuoteRequest("SAVE20"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Checkout_WithCoupon_ChargesDiscountedTotal_AndShowsTimeline()
    {
        var c = await CustomerAsync("tracking@example.com");
        var monitor = (await ListAsync("search=monitor")).Items.Single();
        await c.PostAsJsonAsync("/api/cart/items", new CartItemRequest(monitor.Id, 1));

        var order = (await (await c.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St", null, "SAVE20"))).Content.ReadFromJsonAsync<OrderDto>())!;
        Assert.Equal(229.00m, order.Total);
        Assert.Equal(249.00m, order.Subtotal);
        Assert.Equal(20.00m, order.Discount);
        Assert.Equal(["Order placed", "Payment received", "Shipped", "Delivered"], order.Timeline!.Select(t => t.Step));
        Assert.Equal([true, false, false, false], order.Timeline!.Select(t => t.Reached));
        Assert.NotNull(order.Timeline![0].AtUtc);

        var paid = (await (await c.PostAsJsonAsync($"/api/orders/{order.Id}/pay", new PayRequest("tok_demo"))).Content.ReadFromJsonAsync<OrderDto>())!;
        Assert.Equal([true, true, false, false], paid.Timeline!.Select(t => t.Reached));
    }

    [Fact]
    public async Task Checkout_WithBadCoupon_IsRejected_AndKeepsTheCart()
    {
        var c = await CustomerAsync("badcoupon@example.com");
        var mouse = (await ListAsync("search=mouse")).Items.Single();
        await c.PostAsJsonAsync("/api/cart/items", new CartItemRequest(mouse.Id, 1));
        var r = await c.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St", null, "BOGUS"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Single((await c.GetFromJsonAsync<CartDto>("/api/cart"))!.Lines);
    }

    [Fact]
    public async Task CancelledOrder_Timeline_EndsInCancelled()
    {
        var c = await CustomerAsync("cancel-timeline@example.com");
        var mouse = (await ListAsync("search=mouse")).Items.Single();
        await c.PostAsJsonAsync("/api/cart/items", new CartItemRequest(mouse.Id, 1));
        var order = (await (await c.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St"))).Content.ReadFromJsonAsync<OrderDto>())!;
        var admin = await AdminAsync();
        var cancelled = (await (await admin.PutAsJsonAsync($"/api/admin/orders/{order.Id}/status", new UpdateOrderStatusRequest(OrderStatus.Cancelled))).Content.ReadFromJsonAsync<OrderDto>())!;
        Assert.Equal(["Order placed", "Cancelled"], cancelled.Timeline!.Select(t => t.Step));
    }

    [Fact]
    public async Task Analytics_IsAdminOnly_AndCoversFourteenDays()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/admin/analytics")).StatusCode);
        var customer = await CustomerAsync("analytics-cust@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/admin/analytics")).StatusCode);

        var mouse = (await ListAsync("search=mouse")).Items.Single();
        await customer.PostAsJsonAsync("/api/cart/items", new CartItemRequest(mouse.Id, 2));
        await customer.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St"));

        var a = (await (await AdminAsync()).GetFromJsonAsync<AnalyticsDto>("/api/admin/analytics"))!;
        Assert.Equal(14, a.RevenueByDay.Count);
        Assert.True(a.RevenueByDay.Last().Revenue >= 39.98m);
        Assert.Contains(a.TopProducts, t => t.Name == "Wireless Mouse" && t.Units >= 2);
        Assert.Contains(a.OrdersByStatus, s => s.Status == "Pending");
    }
}
