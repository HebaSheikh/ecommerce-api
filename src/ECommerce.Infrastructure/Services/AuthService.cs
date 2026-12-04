using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly ECommerceDbContext _db;
    private readonly ITokenService _tokens;
    private readonly PasswordHasher<User> _hasher = new();
    private readonly JwtOptions _options;

    private readonly INotificationService? _notifications;

    public AuthService(ECommerceDbContext db, ITokenService tokens, IOptions<JwtOptions> options, INotificationService? notifications = null)
    {
        _notifications = notifications;
        _db = db;
        _tokens = tokens;
        _options = options.Value;
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private async Task<AuthResponse> IssueAsync(User user)
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = Hash(raw),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_options.RefreshTokenDays)
        });
        await _db.SaveChangesAsync();
        return new AuthResponse(_tokens.CreateToken(user), user.Email, user.Role, raw);
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
            throw new ServiceException("An account with this email already exists.", 409);

        var user = new User { Email = email, FullName = request.FullName.Trim(), Role = Roles.Customer };
        user.PasswordHash = _hasher.HashPassword(user, request.Password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        if (_notifications is not null)
            await _notifications.NotifyAsync(user.Id, "Welcome", $"Hi {user.FullName}, your account is ready.");

        return await IssueAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            throw new ServiceException("Invalid email or password.", 401);

        return await IssueAsync(user);
    }

    public async Task<AuthResponse> RefreshAsync(string refreshToken)
    {
        var hash = Hash(refreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash)
                     ?? throw new ServiceException("Invalid refresh token.", 401);

        if (stored.RevokedAtUtc is not null)
        {
            // A rotated token was presented again: treat it as stolen and end every session of this user.
            var all = await _db.RefreshTokens.Where(t => t.UserId == stored.UserId && t.RevokedAtUtc == null).ToListAsync();
            foreach (var t in all) t.RevokedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            throw new ServiceException("Invalid refresh token.", 401);
        }
        if (stored.ExpiresAtUtc <= DateTime.UtcNow)
            throw new ServiceException("Refresh token expired.", 401);

        var user = await _db.Users.FindAsync(stored.UserId)
                   ?? throw new ServiceException("Invalid refresh token.", 401);
        stored.RevokedAtUtc = DateTime.UtcNow;
        return await IssueAsync(user);
    }

    public async Task LogoutAsync(string refreshToken)
    {
        var hash = Hash(refreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (stored is { RevokedAtUtc: null })
        {
            stored.RevokedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }
}
