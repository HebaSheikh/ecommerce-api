using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Infrastructure.Payments;
using ECommerce.Infrastructure.Services;

namespace ECommerce.Tests;

public class LowLimitFactory : ApiFactory
{
    protected override int AuthPermitLimit => 3;
}

public class RateLimitTests : IClassFixture<LowLimitFactory>
{
    private readonly LowLimitFactory _factory;
    public RateLimitTests(LowLimitFactory factory) => _factory = factory;

    [Fact]
    public async Task AuthEndpoints_AreRateLimited_ButOtherEndpointsAreNot()
    {
        var client = _factory.CreateClient();
        var bad = new LoginRequest("nobody@test.local", "wrong-password");

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", bad)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", bad)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/products")).StatusCode);
    }
}

public class RefreshTokenAndPaymentTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public RefreshTokenAndPaymentTests(ApiFactory factory) => _factory = factory;

    private async Task<AuthResponse> RegisterAsync(string email)
    {
        var r = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Passw0rd!", "Tester"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    [Fact]
    public async Task RefreshToken_RotatesAndOldTokenIsRejected()
    {
        var first = await RegisterAsync("refresh1@test.local");
        Assert.False(string.IsNullOrEmpty(first.RefreshToken));
        var client = _factory.CreateClient();

        var r = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var second = (await r.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);

        // The new access token works.
        var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.Token);
        Assert.Equal(HttpStatusCode.OK, (await authed.GetAsync("/api/orders")).StatusCode);

        // Reusing the rotated token fails and also ends the newer session (theft protection).
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(second.RefreshToken))).StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesRefreshToken_AndUnknownTokensAreRejected()
    {
        var auth = await RegisterAsync("refresh2@test.local");
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(auth.RefreshToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(auth.RefreshToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest("not-a-real-token"))).StatusCode);
    }

    private async Task<(HttpClient client, OrderDto order)> OrderAsync(string email)
    {
        var auth = await RegisterAsync(email);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        var page = await client.GetFromJsonAsync<PagedResult<Product>>("/api/products?search=keyboard");
        var product = Assert.Single(page!.Items);
        await client.PostAsJsonAsync("/api/cart/items", new CartItemRequest(product.Id, 1));
        var order = await (await client.PostAsJsonAsync("/api/orders/checkout", new CheckoutRequest("1 Test St"))).Content.ReadFromJsonAsync<OrderDto>();
        return (client, order!);
    }

    [Fact]
    public async Task Pay_ThroughThePaymentPath_MarksOrderPaid_AndCannotBePaidTwice()
    {
        var (client, order) = await OrderAsync("pay1@test.local");
        var paid = await client.PostAsJsonAsync($"/api/orders/{order.Id}/pay", new PayRequest("tok_any"));
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        var dto = (await paid.Content.ReadFromJsonAsync<OrderDto>())!;
        Assert.Equal("Paid", dto.Status);
        Assert.StartsWith("pi_sandbox_", dto.PaymentReference);

        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/orders/{order.Id}/pay", new PayRequest("tok_any"))).StatusCode);
    }

    [Fact]
    public async Task Pay_DeclinedToken_Returns402_AndOrderStaysPending()
    {
        var (client, order) = await OrderAsync("pay2@test.local");
        var r = await client.PostAsJsonAsync($"/api/orders/{order.Id}/pay", new PayRequest(SandboxPaymentGateway.DeclinedToken));
        Assert.Equal(HttpStatusCode.PaymentRequired, r.StatusCode);
        var after = await client.GetFromJsonAsync<OrderDto>($"/api/orders/{order.Id}");
        Assert.Equal("Pending", after!.Status);
        Assert.Null(after.PaymentReference);
    }

    [Fact]
    public async Task Pay_OtherUsersOrder_IsNotFound()
    {
        var (_, order) = await OrderAsync("pay3@test.local");
        var other = await RegisterAsync("pay4@test.local");
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", other.Token);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/orders/{order.Id}/pay", new PayRequest("tok_any"))).StatusCode);
    }
}
