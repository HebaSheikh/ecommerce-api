using ECommerce.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Tests;

/// <summary>An isolated in-memory SQLite database per test.</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    public ECommerceDbContext Context { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Context = new ECommerceDbContext(new DbContextOptionsBuilder<ECommerceDbContext>().UseSqlite(_connection).Options);
        Context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
