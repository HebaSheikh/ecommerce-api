using ECommerce.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Data;

public static class DbSeeder
{
    /// <summary>
    /// Inserts demo products when the catalogue is empty and, only if credentials are supplied,
    /// creates the first admin user. The database schema must already exist (apply migrations first).
    /// </summary>
    public static async Task SeedAsync(ECommerceDbContext db, string? adminEmail, string? adminPassword)
    {
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword)
            && !await db.Users.AnyAsync(u => u.Role == Roles.Admin))
        {
            var admin = new User { Email = adminEmail.Trim().ToLowerInvariant(), FullName = "Store Admin", Role = Roles.Admin };
            admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, adminPassword);
            db.Users.Add(admin);
        }

        if (!await db.Products.AnyAsync())
        {
            db.Products.AddRange(
                new Product { Name = "Wireless Mouse", Description = "2.4 GHz optical mouse", Category = "Accessories", Price = 19.99m, Stock = 50 },
                new Product { Name = "Mechanical Keyboard", Description = "Tenkeyless, brown switches", Category = "Accessories", Price = 79.90m, Stock = 25 },
                new Product { Name = "27-inch Monitor", Description = "1440p IPS display", Category = "Displays", Price = 249.00m, Stock = 10 },
                new Product { Name = "USB-C Hub", Description = "7-in-1 hub with HDMI", Category = "Accessories", Price = 34.50m, Stock = 4 },
                new Product { Name = "Foldable Laptop Stand", Description = "Adjustable aluminium stand for laptops up to 17 inches", Category = "Accessories", Price = 29.00m, Stock = 40 },
                new Product { Name = "HD Webcam", Description = "1080p webcam with a built-in microphone", Category = "Accessories", Price = 54.90m, Stock = 18 },
                new Product { Name = "Wireless Headphones", Description = "Bluetooth over-ear headphones, 30 hour battery", Category = "Audio", Price = 89.00m, Stock = 22 },
                new Product { Name = "Studio Headphones", Description = "Wired closed-back headphones for mixing and editing", Category = "Audio", Price = 129.00m, Stock = 12 },
                new Product { Name = "Bluetooth Speaker", Description = "Portable waterproof speaker", Category = "Audio", Price = 59.90m, Stock = 30 },
                new Product { Name = "Wireless Earbuds", Description = "True wireless earbuds with a charging case", Category = "Audio", Price = 49.50m, Stock = 3 },
                new Product { Name = "USB Microphone", Description = "Cardioid USB microphone for calls and streaming", Category = "Audio", Price = 74.00m, Stock = 15 },
                new Product { Name = "Desk Lamp", Description = "Adjustable desk lamp with a warm light", Category = "Home Office", Price = 24.90m, Stock = 35 },
                new Product { Name = "Office Chair", Description = "Ergonomic chair with adjustable height", Category = "Home Office", Price = 189.00m, Stock = 8 },
                new Product { Name = "Game Controller", Description = "Wired gamepad for PC", Category = "Gaming", Price = 27.50m, Stock = 45 },
                new Product { Name = "Smartwatch", Description = "Fitness and notification watch with heart rate sensor", Category = "Wearables", Price = 119.00m, Stock = 14 },
                new Product { Name = "Fitness Band", Description = "Slim activity tracker with a 14 day battery", Category = "Wearables", Price = 39.90m, Stock = 28 });
        }

        await db.SaveChangesAsync();
    }
}
