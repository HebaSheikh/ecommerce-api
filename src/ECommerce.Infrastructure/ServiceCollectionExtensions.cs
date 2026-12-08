using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using ECommerce.Infrastructure.Payments;
using ECommerce.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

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

        // Email transport: "File" (default, writes .eml files to Email:OutboxPath, nothing is sent) or "Smtp".
        if (string.Equals(config["Email:Transport"], "Smtp", StringComparison.OrdinalIgnoreCase))
            services.AddTransient<IEmailSender, SmtpEmailSender>();
        else
            services.AddTransient<IEmailSender, FileEmailSender>();

        // Rate limit store: "Database" (default) or "Redis" (needs RateLimit:RedisConnection).
        if (string.Equals(config["RateLimit:Store"], "Redis", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
                ConnectionMultiplexer.Connect(config["RateLimit:RedisConnection"] ?? throw new InvalidOperationException("RateLimit:RedisConnection is required for the Redis rate limit store.")));
            services.AddScoped<IRateLimitStore>(sp => new RedisRateLimitStore(
                sp.GetRequiredService<IConnectionMultiplexer>().GetDatabase(),
                config.GetValue("RateLimit:AuthWindowSeconds", 60)));
        }
        else
        {
            services.AddScoped<IRateLimitStore, DbRateLimitStore>();
        }
        // Payments: "Sandbox" (default, moves no money) or "Stripe" (needs Payments:Stripe keys).
        var paymentProvider = config["Payments:Provider"] ?? "Sandbox";

        services.Configure<StripeOptions>(config.GetSection(StripeOptions.SectionName));
        services.AddSingleton<IPaymentGateway>(new SandboxPaymentGateway(
            config["Payments:Sandbox:WebhookSecret"] ?? "sandbox_webhook_secret"));
        services.AddHttpClient<StripePaymentGateway>();
        services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<StripePaymentGateway>());

        services.AddScoped<IPaymentService>(sp => new PaymentService(
            sp.GetRequiredService<ECommerceDbContext>(),
            sp.GetServices<IPaymentGateway>(),
            paymentProvider,
            sp.GetService<INotificationService>()));

        services.AddScoped<IOrderService, OrderService>();
        return services;
    }
}
