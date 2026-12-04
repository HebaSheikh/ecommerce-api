using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ECommerce.Migrations.SqlServer;

/// <summary>Used by `dotnet ef` only. Creates the context with the SQL Server provider (no connection is opened when generating migrations).</summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<ECommerceDbContext>
{
    public ECommerceDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ECommerceDbContext>()
            .UseSqlServer("Server=(local);Database=ECommerceDesignTime;Trusted_Connection=True;TrustServerCertificate=True",
                o => o.MigrationsAssembly(typeof(DesignTimeFactory).Assembly.GetName().Name))
            .Options;
        return new ECommerceDbContext(options);
    }
}
