using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ECommerce.Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    protected virtual int AuthPermitLimit => 1000;

    private readonly string _dbFile = Path.Combine(Path.GetTempPath(), $"ecommerce-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", "integration-test-signing-key-0123456789abcdef");
        builder.UseSetting("Database:Migrate", "true");
        builder.UseSetting("RateLimit:AuthPermitLimit", AuthPermitLimit.ToString());
        builder.UseSetting("Seed:Enabled", "true");
        builder.UseSetting("Seed:AdminEmail", "admin@test.local");
        builder.UseSetting("Seed:AdminPassword", "Admin#Test123");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbFile}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbFile)) File.Delete(_dbFile);
    }
}

public class ApiIntegrationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ApiIntegrationTests(ApiFactory factory) => _factory = factory;

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!.Token;
    }

    private static HttpClient Authorised(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Products_ArePublic_ButWritingNeedsAdmin()
    {
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/api/products")).StatusCode);

        var create = new ProductRequest("Test Item", "x", "Misc", 5m, 5);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/products", create)).StatusCode);

        await anon.PostAsJsonAsync("/api/auth/register", new RegisterRequest("cust1@test.local", "Passw0rd!", "Cust"));
        var custToken = await LoginAsync(_factory.CreateClient(), "cust1@test.local", "Passw0rd!");
        var cust = Authorised(_factory.CreateClient(), custToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await cust.PostAsJsonAsync("/api/products", create)).StatusCode);

        var adminToken = await LoginAsync(_factory.CreateClient(), "admin@test.local", "Admin#Test123");
        var admin = Authorised(_factory.CreateClient(), adminToken);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/products", create)).StatusCode);
    }

    [Fact]
    public async Task CustomerCanShopEndToEnd_AndAdminSeesIt()
    {
        var client = _factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("shopper@test.local", "Passw0rd!", "Shopper"));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var token = (await reg.Content.ReadFromJsonAsync<AuthResponse>())!.Token;
        var shopper = Authorised(_factory.CreateClient(), token);

        var page = await shopper.GetFromJsonAsync<PagedResult<Product>>("/api/products?search=mouse");
        var mouse = Assert.Single(page!.Items);

        var cart = await (await shopper.PostAsJsonAsync("/api/cart/items", new CartItemRequest(mouse.Id, 2)))
            .Content.ReadFromJsonAsync<CartDto>();
        Assert.Equal(mouse.Price * 2, cart!.Total);

        var checkout = await shopper.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("12 Nile St, Cairo"));
        Assert.Equal(HttpStatusCode.Created, checkout.StatusCode);
        var order = await checkout.Content.ReadFromJsonAsync<OrderDto>();
        Assert.Equal(mouse.Price * 2, order!.Total);

        var mine = await shopper.GetFromJsonAsync<List<OrderDto>>("/api/orders");
        Assert.Contains(mine!, o => o.Id == order.Id);

        // Customers cannot reach admin endpoints.
        Assert.Equal(HttpStatusCode.Forbidden, (await shopper.GetAsync("/api/admin/summary")).StatusCode);

        var admin = Authorised(_factory.CreateClient(), await LoginAsync(_factory.CreateClient(), "admin@test.local", "Admin#Test123"));
        var summary = await admin.GetFromJsonAsync<AdminSummaryDto>("/api/admin/summary");
        Assert.True(summary!.OrderCount >= 1);
        var shipped = await admin.PutAsJsonAsync($"/api/admin/orders/{order.Id}/status", new UpdateOrderStatusRequest(OrderStatus.Shipped));
        Assert.Equal(HttpStatusCode.OK, shipped.StatusCode);
    }

    [Fact]
    public async Task InvalidInput_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("not-an-email", "short", "X"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
