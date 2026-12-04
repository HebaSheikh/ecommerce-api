using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;

namespace ECommerce.Tests;

public class StorefrontExtrasTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public StorefrontExtrasTests(ApiFactory factory) => _factory = factory;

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

    private async Task<Product> ProductAsync(string search)
    {
        var page = await _factory.CreateClient().GetFromJsonAsync<PagedResult<Product>>($"/api/products?search={search}");
        return Assert.Single(page!.Items);
    }

    [Fact]
    public async Task ProductImage_SeededProductIsAPhoto_OtherIsAGeneratedSvg()
    {
        // The seeded Wireless Mouse has a freely licensed photo (README: Image credits).
        var seeded = await ProductAsync("mouse");
        var photo = await _factory.CreateClient().GetAsync($"/api/products/{seeded.Id}/image");
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType!.MediaType);

        // An admin-created product still gets the generated SVG illustration.
        var admin = await AdminAsync();
        var created = await admin.PostAsJsonAsync("/api/products", new ProductRequest("Wall Poster", "Print", "Decor", 9.99m, 3));
        var other = await created.Content.ReadFromJsonAsync<Product>();
        var svg = await _factory.CreateClient().GetAsync($"/api/products/{other!.Id}/image");
        Assert.Equal("image/svg+xml", svg.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("<svg", await svg.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reviews_OnePerUser_AverageAndVerifiedPurchase()
    {
        var p = await ProductAsync("keyboard");
        var a = await CustomerAsync("rev-a@test.local");
        var b = await CustomerAsync("rev-b@test.local");

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().PutAsJsonAsync($"/api/products/{p.Id}/reviews", new ReviewRequest(5, "x"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PutAsJsonAsync($"/api/products/{p.Id}/reviews", new ReviewRequest(6, "too high"))).StatusCode);

        // a buys the product, then reviews it; b reviews without buying.
        await a.PostAsJsonAsync("/api/cart/items", new CartItemRequest(p.Id, 1));
        await a.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St"));
        await a.PutAsJsonAsync($"/api/products/{p.Id}/reviews", new ReviewRequest(5, "Great"));
        await a.PutAsJsonAsync($"/api/products/{p.Id}/reviews", new ReviewRequest(4, "Great, edited")); // same user: updates
        await b.PutAsJsonAsync($"/api/products/{p.Id}/reviews", new ReviewRequest(2, "Meh"));

        var list = (await b.GetFromJsonAsync<ReviewListDto>($"/api/products/{p.Id}/reviews"))!;
        Assert.Equal(2, list.Count);
        Assert.Equal(3.0, list.AverageRating);
        Assert.True(list.Reviews.Single(r => r.Rating == 4).VerifiedPurchase);
        Assert.False(list.Reviews.Single(r => r.Rating == 2).VerifiedPurchase);
        Assert.True(list.Reviews.Single(r => r.Rating == 2).Mine);

        Assert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync($"/api/products/{p.Id}/reviews")).StatusCode);
        Assert.Equal(1, (await b.GetFromJsonAsync<ReviewListDto>($"/api/products/{p.Id}/reviews"))!.Count);
    }

    [Fact]
    public async Task Wishlist_AddIsIdempotent_AndRemoves()
    {
        var p = await ProductAsync("monitor");
        var c = await CustomerAsync("wish@test.local");
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsync($"/api/wishlist/{p.Id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsync($"/api/wishlist/{p.Id}", null)).StatusCode);
        Assert.Single((await c.GetFromJsonAsync<List<Product>>("/api/wishlist"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PutAsync("/api/wishlist/99999", null)).StatusCode);
        await c.DeleteAsync($"/api/wishlist/{p.Id}");
        Assert.Empty((await c.GetFromJsonAsync<List<Product>>("/api/wishlist"))!);
    }

    [Fact]
    public async Task Addresses_DefaultHandling_OwnershipAndCheckoutByAddressId()
    {
        var c = await CustomerAsync("addr@test.local");
        var home = (await (await c.PostAsJsonAsync("/api/addresses", new AddressRequest("Home", "1 Nile St", "Cairo", "Egypt"))).Content.ReadFromJsonAsync<AddressDto>())!;
        Assert.True(home.IsDefault); // the first address becomes the default
        var work = (await (await c.PostAsJsonAsync("/api/addresses", new AddressRequest("Work", "9 Tahrir Sq", "Cairo", "Egypt", true))).Content.ReadFromJsonAsync<AddressDto>())!;
        var all = (await c.GetFromJsonAsync<List<AddressDto>>("/api/addresses"))!;
        Assert.Equal(work.Id, all.Single(a => a.IsDefault).Id);

        var other = await CustomerAsync("addr2@test.local");
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/addresses/{home.Id}")).StatusCode);

        var p = await ProductAsync("mouse");
        await c.PostAsJsonAsync("/api/cart/items", new CartItemRequest(p.Id, 1));
        var order = (await (await c.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest(null, work.Id))).Content.ReadFromJsonAsync<OrderDto>())!;
        Assert.Equal("9 Tahrir Sq, Cairo, Egypt", order.ShippingAddress);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest())).StatusCode);

        await c.DeleteAsync($"/api/addresses/{work.Id}");
        Assert.True((await c.GetFromJsonAsync<List<AddressDto>>("/api/addresses"))!.Single().IsDefault);
    }

    [Fact]
    public async Task StockReservation_CartHoldsStockFromOtherCustomers()
    {
        var admin = _factory.CreateClient();
        var token = (await (await admin.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@test.local", "Admin#Test123"))).Content.ReadFromJsonAsync<AuthResponse>())!.Token;
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var created = (await (await admin.PostAsJsonAsync("/api/products", new ProductRequest("Rare Widget", "limited", "Misc", 10m, 3))).Content.ReadFromJsonAsync<Product>())!;

        var a = await CustomerAsync("hold-a@test.local");
        var b = await CustomerAsync("hold-b@test.local");
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync("/api/cart/items", new CartItemRequest(created.Id, 2))).StatusCode);

        // b can only get the remaining unit while a holds two.
        var tooMany = await b.PostAsJsonAsync("/api/cart/items", new CartItemRequest(created.Id, 2));
        Assert.Equal(HttpStatusCode.Conflict, tooMany.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await b.PostAsJsonAsync("/api/cart/items", new CartItemRequest(created.Id, 1))).StatusCode);
        var cart = (await a.GetFromJsonAsync<CartDto>("/api/cart"))!;
        Assert.NotNull(cart.ReservedUntilUtc);
        Assert.True(cart.ReservedUntilUtc > DateTime.UtcNow.AddMinutes(25));

        // When a removes the line, the units are free again.
        await a.DeleteAsync($"/api/cart/items/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, (await b.PutAsJsonAsync($"/api/cart/items/{created.Id}", new SetQuantityBody(3))).StatusCode);
    }

    private record SetQuantityBody(int Quantity);

    [Fact]
    public async Task Notifications_AreStoredNotSent_ForRegistrationOrderAndPayment()
    {
        var c = await CustomerAsync("notify@test.local");
        var p = await ProductAsync("mouse");
        await c.PostAsJsonAsync("/api/cart/items", new CartItemRequest(p.Id, 1));
        var order = (await (await c.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St"))).Content.ReadFromJsonAsync<OrderDto>())!;
        await c.PostAsJsonAsync($"/api/orders/{order.Id}/pay", new PayRequest("tok_ok"));
        var list = (await c.GetFromJsonAsync<List<NotificationDto>>("/api/notifications"))!;
        Assert.Contains(list, n => n.Subject == "Welcome");
        Assert.Contains(list, n => n.Subject.StartsWith("Order #") && n.Subject.EndsWith("received"));
        Assert.Contains(list, n => n.Subject.StartsWith("Payment received"));
    }
}

public class SharedRateLimitTests : IClassFixture<LowLimitFactory>
{
    private readonly LowLimitFactory _factory;
    public SharedRateLimitTests(LowLimitFactory factory) => _factory = factory;

    [Fact]
    public async Task RateLimitCounters_LiveInTheDatabase_SoNewServerInstancesShareThem()
    {
        var bad = new LoginRequest("x@test.local", "wrong");
        var first = _factory.CreateClient();
        for (var i = 0; i < 3; i++) await first.PostAsJsonAsync("/api/auth/login", bad);

        // A second server instance on the same database starts with the first one's counters.
        using var second = _factory.WithWebHostBuilder(_ => { });
        Assert.Equal(HttpStatusCode.TooManyRequests, (await second.CreateClient().PostAsJsonAsync("/api/auth/login", bad)).StatusCode);
    }
}
