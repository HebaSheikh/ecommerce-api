using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using ECommerce.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DbContext and services. Database:Provider selects "Sqlite" (default, no setup needed)
    /// or "SqlServer"; the connection string comes from ConnectionStrings:Default.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var provider = config["Database:Provider"] ?? "Sqlite";
        var connection = config.GetConnectionString("Default") ?? "Data Source=ecommerce.db";

        services.AddDbContext<ECommerceDbContext>(options =>
        {
            if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
                options.UseSqlServer(connection, o => o.MigrationsAssembly("ECommerce.Migrations.SqlServer"));
            else
                options.UseSqlite(connection, o => o.MigrationsAssembly("ECommerce.Migrations.Sqlite"));
        });

        services.Configure<JwtOptions>(config.GetSection(JwtOptions.SectionName));
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IWishlistService, WishlistService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<IPaymentProvider, SimulatedPaymentProvider>();
        services.AddScoped<IOrderService, OrderService>();
        return services;
    }
}
