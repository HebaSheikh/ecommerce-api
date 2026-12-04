using ECommerce.API.Controllers;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using ECommerce.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace ECommerce.Tests;

public class Round4Tests
{
    // --- Product photos ---

    [Fact]
    public void Seeded_products_have_real_photos_and_others_fall_back_to_svg()
    {
        Assert.True(ProductPhotos.TryGet("Wireless Mouse", out var jpeg));
        Assert.True(jpeg.Length > 1000);
        Assert.Equal(0xFF, jpeg[0]); // JPEG magic bytes
        Assert.Equal(0xD8, jpeg[1]);

        Assert.False(ProductPhotos.TryGet("Some Admin-Created Product", out _));
        var svg = ProductImage.Render(new Product { Name = "Some Admin-Created Product", Category = "Misc" });
        Assert.Contains("<svg", svg);
    }

    // --- File email sender ---

    [Fact]
    public async Task File_transport_writes_an_eml_and_sends_nothing()
    {
        var outbox = Path.Combine(Path.GetTempPath(), "outbox-" + Guid.NewGuid().ToString("N"));
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Email:OutboxPath"] = outbox })
            .Build();
        var sender = new FileEmailSender(config, NullLogger<FileEmailSender>.Instance);

        await sender.SendAsync("user@test.local", "Order #1 received", "Thanks for your order.");

        var file = Assert.Single(Directory.GetFiles(outbox, "*.eml"));
        var text = await File.ReadAllTextAsync(file);
        Assert.Contains("To: user@test.local", text);
        Assert.Contains("Subject: Order #1 received", text);
        Assert.Contains("Thanks for your order.", text);
        Directory.Delete(outbox, true);
    }

    [Fact]
    public async Task Notification_service_stores_the_notification_and_writes_the_email_file()
    {
        using var db = new TestDb();
        var outbox = Path.Combine(Path.GetTempPath(), "outbox-" + Guid.NewGuid().ToString("N"));
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Email:OutboxPath"] = outbox })
            .Build();
        var sender = new FileEmailSender(config, NullLogger<FileEmailSender>.Instance);
        var service = new NotificationService(db.Context, NullLogger<NotificationService>.Instance, sender);

        var user = new User { Email = "shopper@test.local", FullName = "Shop Per", PasswordHash = "x", Role = "Customer" };
        db.Context.Users.Add(user);
        await db.Context.SaveChangesAsync();

        await service.NotifyAsync(user.Id, "Welcome", "Your account is ready.");

        Assert.Single(db.Context.Notifications);
        var file = Assert.Single(Directory.GetFiles(outbox, "*.eml"));
        Assert.Contains("To: shopper@test.local", await File.ReadAllTextAsync(file));
        Directory.Delete(outbox, true);
    }

    // --- Rate limit stores ---

    [Fact]
    public async Task Database_store_counts_requests_per_key_and_window()
    {
        using var db = new TestDb();
        var store = new DbRateLimitStore(db.Context);

        Assert.Equal(1, await store.IncrementAsync("auth:1.2.3.4", 100));
        Assert.Equal(2, await store.IncrementAsync("auth:1.2.3.4", 100));
        Assert.Equal(1, await store.IncrementAsync("auth:1.2.3.4", 101)); // new window
        Assert.Equal(1, await store.IncrementAsync("auth:5.6.7.8", 100)); // different key

        await store.PruneAsync(100);
        Assert.DoesNotContain(db.Context.RateLimitCounters, c => c.WindowStart < 100);
    }

    [Fact]
    public async Task Redis_store_uses_incr_with_expiry_and_returns_the_count()
    {
        var database = new Mock<IDatabase>();
        database
            .Setup(d => d.ScriptEvaluateAsync(
                It.Is<string>(s => s.Contains("INCR") && s.Contains("EXPIRE")),
                It.IsAny<RedisKey[]>(),
                It.IsAny<RedisValue[]>(),
                It.IsAny<CommandFlags>()))
            .ReturnsAsync(RedisResult.Create((RedisValue)7L));
        var store = new RedisRateLimitStore(database.Object, 60);

        var count = await store.IncrementAsync("auth:1.2.3.4", 100);

        Assert.Equal(7, count);
        database.Verify(d => d.ScriptEvaluateAsync(
            It.IsAny<string>(),
            It.Is<RedisKey[]>(k => k[0] == "ratelimit:auth:1.2.3.4:100"),
            It.IsAny<RedisValue[]>(),
            It.IsAny<CommandFlags>()), Times.Once);
    }
}
