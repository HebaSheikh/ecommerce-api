using ECommerce.Core.Dtos;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace ECommerce.Tests;

public class AuthServiceTests
{
    private static AuthService Create(TestDb db) =>
        new(db.Context, new TokenService(Options.Create(new JwtOptions { Key = new string('k', 40) })),
            Options.Create(new JwtOptions { Key = new string('k', 40) }));

    [Fact]
    public async Task Register_ThenLogin_ReturnsToken()
    {
        using var db = new TestDb();
        var auth = Create(db);

        await auth.RegisterAsync(new RegisterRequest("Ann@Example.com", "Passw0rd!", "Ann"));
        var login = await auth.LoginAsync(new LoginRequest("ann@example.com", "Passw0rd!"));

        Assert.False(string.IsNullOrWhiteSpace(login.Token));
        Assert.Equal("Customer", login.Role);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Throws409()
    {
        using var db = new TestDb();
        var auth = Create(db);
        await auth.RegisterAsync(new RegisterRequest("a@example.com", "Passw0rd!", "A"));

        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            auth.RegisterAsync(new RegisterRequest("A@example.com", "Passw0rd!", "A")));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Throws401()
    {
        using var db = new TestDb();
        var auth = Create(db);
        await auth.RegisterAsync(new RegisterRequest("a@example.com", "Passw0rd!", "A"));

        var ex = await Assert.ThrowsAsync<ServiceException>(() => auth.LoginAsync(new LoginRequest("a@example.com", "nope")));
        Assert.Equal(401, ex.StatusCode);
    }
}
