using ECommerce.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Data;

public class ECommerceDbContext : DbContext
{
    public ECommerceDbContext(DbContextOptions<ECommerceDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<RateLimitCounter> RateLimitCounters => Set<RateLimitCounter>();
    public DbSet<PaymentIntent> PaymentIntents => Set<PaymentIntent>();
    public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
    public DbSet<PaymentRefund> PaymentRefunds => Set<PaymentRefund>();
    public DbSet<ProcessedWebhookEvent> ProcessedWebhookEvents => Set<ProcessedWebhookEvent>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(256);
        });

        b.Entity<Product>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(200);
            e.Property(p => p.Price).HasPrecision(18, 2);
        });

        b.Entity<CartItem>(e =>
        {
            e.HasIndex(c => new { c.UserId, c.ProductId }).IsUnique();
            e.HasOne(c => c.Product).WithMany().HasForeignKey(c => c.ProductId);
        });

        b.Entity<Order>(e =>
        {
            e.Property(o => o.Total).HasPrecision(18, 2);
            e.HasMany(o => o.Items).WithOne().HasForeignKey(i => i.OrderId);
        });

        b.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.Property(t => t.TokenHash).HasMaxLength(64);
        });

        b.Entity<Review>(e =>
        {
            e.HasIndex(r => new { r.ProductId, r.UserId }).IsUnique();
            e.Property(r => r.AuthorName).HasMaxLength(200);
            e.Property(r => r.Comment).HasMaxLength(1000);
        });
        b.Entity<WishlistItem>(e => e.HasIndex(w => new { w.UserId, w.ProductId }).IsUnique());
        b.Entity<Address>(e =>
        {
            e.HasIndex(a => a.UserId);
            e.Property(a => a.Label).HasMaxLength(50);
            e.Property(a => a.Line1).HasMaxLength(200);
            e.Property(a => a.City).HasMaxLength(100);
            e.Property(a => a.Country).HasMaxLength(100);
        });
        b.Entity<Notification>(e =>
        {
            e.HasIndex(n => n.UserId);
            e.Property(n => n.Subject).HasMaxLength(200);
        });
        b.Entity<RateLimitCounter>(e =>
        {
            e.HasIndex(c => new { c.Key, c.WindowStart }).IsUnique();
            e.Property(c => c.Key).HasMaxLength(100);
        });

        b.Entity<OrderItem>(e => e.Property(i => i.UnitPrice).HasPrecision(18, 2));

        b.Entity<PaymentIntent>(e =>
        {
            e.HasIndex(i => i.PublicId).IsUnique();
            e.HasIndex(i => i.ProviderReference);
            e.HasIndex(i => i.OrderId);
            e.Property(i => i.PublicId).HasMaxLength(40);
            e.Property(i => i.Amount).HasPrecision(18, 2);
            e.Property(i => i.Currency).HasMaxLength(3);
            e.Property(i => i.Provider).HasMaxLength(20);
            e.Property(i => i.ProviderReference).HasMaxLength(120);
            e.Property(i => i.FailureCode).HasMaxLength(60);
            e.Property(i => i.FailureMessage).HasMaxLength(300);
            e.HasMany(i => i.Attempts).WithOne().HasForeignKey(a => a.PaymentIntentId);
            e.HasMany(i => i.Refunds).WithOne().HasForeignKey(r => r.PaymentIntentId);
            e.Ignore(i => i.RefundedAmount);
        });

        b.Entity<PaymentAttempt>(e =>
        {
            e.Property(a => a.CardBrand).HasMaxLength(30);
            e.Property(a => a.CardLast4).HasMaxLength(4);
            e.Property(a => a.ProviderReference).HasMaxLength(120);
            e.Property(a => a.ErrorCode).HasMaxLength(60);
            e.Property(a => a.ErrorMessage).HasMaxLength(300);
            e.Property(a => a.IdempotencyKey).HasMaxLength(80);
        });

        b.Entity<PaymentRefund>(e =>
        {
            e.HasIndex(r => r.PublicId).IsUnique();
            e.Property(r => r.PublicId).HasMaxLength(40);
            e.Property(r => r.Amount).HasPrecision(18, 2);
            e.Property(r => r.Reason).HasMaxLength(60);
            e.Property(r => r.ProviderReference).HasMaxLength(120);
            e.Property(r => r.FailureMessage).HasMaxLength(300);
        });

        b.Entity<ProcessedWebhookEvent>(e =>
        {
            e.HasIndex(w => new { w.Provider, w.EventId }).IsUnique();
            e.Property(w => w.EventId).HasMaxLength(120);
            e.Property(w => w.Type).HasMaxLength(60);
            e.Property(w => w.Provider).HasMaxLength(20);
        });

        b.Entity<IdempotencyRecord>(e =>
        {
            e.HasIndex(r => new { r.Key, r.Endpoint, r.UserId }).IsUnique();
            e.Property(r => r.Key).HasMaxLength(120);
            e.Property(r => r.Endpoint).HasMaxLength(40);
            e.Property(r => r.RequestHash).HasMaxLength(64);
            e.Property(r => r.ResponseJson).HasMaxLength(8000);
        });
    }
}
