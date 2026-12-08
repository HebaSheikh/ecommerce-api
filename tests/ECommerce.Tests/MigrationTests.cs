using ECommerce.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Tests;

public class MigrationTests
{
    private static ECommerceDbContext CreateSqliteContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<ECommerceDbContext>()
            .UseSqlite(connection, o => o.MigrationsAssembly("ECommerce.Migrations.Sqlite"))
            .Options);

    [Fact]
    public async Task SqliteMigrations_ApplyToAnEmptyDatabase()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var db = CreateSqliteContext(connection);

        await db.Database.MigrateAsync();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(await db.Products.AnyAsync());
    }

    [Fact]
    public void SqliteMigrations_MatchTheCurrentModel()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var db = CreateSqliteContext(connection);

        // Fails when an entity changed without adding a new migration.
        Assert.False(db.Database.HasPendingModelChanges());
    }

    private static ECommerceDbContext CreateSqlServerContext() =>
        new(new DbContextOptionsBuilder<ECommerceDbContext>()
            .UseSqlServer(
                "Server=localhost;Database=unused;User Id=sa;Password=NotARealPassword1!;TrustServerCertificate=True",
                o => o.MigrationsAssembly("ECommerce.Migrations.SqlServer"))
            .Options);

    [Fact]
    public void SqlServerMigrations_MatchTheCurrentModel()
    {
        using var db = CreateSqlServerContext();

        // Fails when an entity changed without adding a SQL Server migration too.
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void SqlServerMigrations_ProduceTSqlForEveryTable()
    {
        using var db = CreateSqlServerContext();

        var script = db.Database.GenerateCreateScript();

        foreach (var table in new[]
                 {
                     "Users", "Products", "Orders", "PaymentIntents", "PaymentAttempts",
                     "PaymentRefunds", "ProcessedWebhookEvents", "IdempotencyRecords",
                 })
        {
            Assert.Contains($"CREATE TABLE [{table}]", script);
        }

        Assert.Contains("IX_IdempotencyRecords_Key_Endpoint_UserId", script);
    }

    [Fact]
    public async Task Seeder_CreatesAdminOnlyWhenCredentialsAreSupplied()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var db = CreateSqliteContext(connection);
        await db.Database.MigrateAsync();

        await DbSeeder.SeedAsync(db, null, null);
        Assert.False(await db.Users.AnyAsync());
        Assert.True(await db.Products.AnyAsync());

        await DbSeeder.SeedAsync(db, "boss@example.com", "Some-Long-Passw0rd");
        Assert.Single(db.Users, u => u.Role == "Admin");
    }
}
