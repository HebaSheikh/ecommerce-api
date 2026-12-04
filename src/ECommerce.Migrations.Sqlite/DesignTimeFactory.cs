using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ECommerce.Migrations.Sqlite;

/// <summary>Used by `dotnet ef` only. Creates the context with the SQLite provider.</summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<ECommerceDbContext>
{
    public ECommerceDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ECommerceDbContext>()
            .UseSqlite("Data Source=design-time.db", o => o.MigrationsAssembly(typeof(DesignTimeFactory).Assembly.GetName().Name))
            .Options;
        return new ECommerceDbContext(options);
    }
}
