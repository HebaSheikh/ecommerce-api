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
                new Product { Name = "USB-C Hub", Description = "7-in-1 hub with HDMI", Category = "Accessories", Price = 34.50m, Stock = 4 });
        }

        await db.SaveChangesAsync();
    }
}
