using ECommerce.Core;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Services;

public class OrderService : IOrderService
{
    private const int LowStockThreshold = 5;
    private readonly ECommerceDbContext _db;

    private readonly IPaymentProvider _payments;
    private readonly INotificationService? _notifications;

    public OrderService(ECommerceDbContext db, IPaymentProvider payments, INotificationService? notifications = null)
    {
        _db = db;
        _payments = payments;
        _notifications = notifications;
    }

    public async Task<OrderDto> CheckoutAsync(int userId, CheckoutRequest request)
    {
        var cart = await _db.CartItems.Include(c => c.Product).Where(c => c.UserId == userId).ToListAsync();
        if (cart.Count == 0) throw new ServiceException("Your cart is empty.");

        var shipping = request.ShippingAddress?.Trim();
        if (request.AddressId is int addressId)
        {
            var saved = await _db.Addresses.AsNoTracking().FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId)
                        ?? throw new ServiceException("Address not found.", 404);
            shipping = $"{saved.Line1}, {saved.City}, {saved.Country}";
        }
        if (string.IsNullOrWhiteSpace(shipping))
            throw new ServiceException("A shipping address is required.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        var order = new Order
        {
            UserId = userId,
            CreatedAtUtc = DateTime.UtcNow,
            ShippingAddress = shipping,
            Status = OrderStatus.Pending
        };

        foreach (var line in cart)
        {
            var product = line.Product!;
            var available = product.Stock - await CartService.HeldByOthersAsync(_db, product.Id, userId);
            if (line.Quantity > available)
                throw new ServiceException($"Not enough stock for '{product.Name}' (available: {Math.Max(available, 0)}).", 409);

            product.Stock -= line.Quantity;
            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = line.Quantity
            });
        }

        var subtotal = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        var discount = string.IsNullOrWhiteSpace(request.CouponCode) ? 0m : Coupons.Discount(request.CouponCode, subtotal);
        order.Total = subtotal - discount;
        _db.Orders.Add(order);
        _db.CartItems.RemoveRange(cart);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        if (_notifications is not null)
            await _notifications.NotifyAsync(userId, $"Order #{order.Id} received", $"Thanks for your order. Total {order.Total:0.00} USD. Status: Pending payment.");
        return ToDto(order);
    }

    public async Task<IReadOnlyList<OrderDto>> ListForUserAsync(int userId)
    {
        var orders = await _db.Orders.AsNoTracking().Include(o => o.Items)
            .Where(o => o.UserId == userId).OrderByDescending(o => o.Id).ToListAsync();
        return orders.Select(ToDto).ToList();
    }

    public async Task<OrderDto> GetForUserAsync(int userId, int orderId)
    {
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);
        return order is null ? throw new ServiceException("Order not found.", 404) : ToDto(order);
    }

    public async Task<IReadOnlyList<OrderDto>> ListAllAsync()
    {
        var orders = await _db.Orders.AsNoTracking().Include(o => o.Items).OrderByDescending(o => o.Id).ToListAsync();
        return orders.Select(ToDto).ToList();
    }

    public async Task<OrderDto> UpdateStatusAsync(int orderId, OrderStatus status)
    {
        var order = await _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == orderId)
                    ?? throw new ServiceException("Order not found.", 404);

        if (order.Status == OrderStatus.Cancelled)
            throw new ServiceException("A cancelled order cannot change status.", 409);

        if (status == OrderStatus.Cancelled)
        {
            // Return the reserved stock to the catalogue.
            var ids = order.Items.Select(i => i.ProductId).ToList();
            var products = await _db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
            foreach (var item in order.Items)
                if (products.TryGetValue(item.ProductId, out var p)) p.Stock += item.Quantity;
        }

        order.Status = status;
        await _db.SaveChangesAsync();
        if (_notifications is not null)
            await _notifications.NotifyAsync(order.UserId, $"Order #{order.Id} is now {status}", $"The status of your order changed to {status}.");
        return ToDto(order);
    }

    public async Task<OrderDto> PayAsync(int userId, int orderId, string paymentToken)
    {
        var order = await _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId)
                    ?? throw new ServiceException("Order not found.", 404);
        if (order.Status != OrderStatus.Pending)
            throw new ServiceException($"Only pending orders can be paid (this order is {order.Status}).", 409);

        var result = await _payments.ChargeAsync(order.Total, "USD", $"order-{order.Id}", paymentToken);
        if (!result.Succeeded)
            throw new ServiceException(result.Error ?? "Payment failed.", 402);

        order.Status = OrderStatus.Paid;
        order.PaymentReference = result.Reference;
        await _db.SaveChangesAsync();
        if (_notifications is not null)
            await _notifications.NotifyAsync(userId, $"Payment received for order #{order.Id}", $"Your simulated payment of {order.Total:0.00} USD succeeded (reference {result.Reference}).");
        return ToDto(order);
    }

    public async Task<AdminSummaryDto> SummaryAsync()
    {
        var revenue = (await _db.Orders.AsNoTracking()
            .Where(o => o.Status != OrderStatus.Cancelled).Select(o => o.Total).ToListAsync()).Sum();

        return new AdminSummaryDto(
            await _db.Products.CountAsync(),
            await _db.Orders.CountAsync(),
            revenue,
            await _db.Products.CountAsync(p => p.Stock <= LowStockThreshold));
    }

    public async Task<AnalyticsDto> AnalyticsAsync()
    {
        var since = DateTime.UtcNow.Date.AddDays(-13);
        var orders = await _db.Orders.AsNoTracking().Include(o => o.Items).ToListAsync();
        var counted = orders.Where(o => o.Status != OrderStatus.Cancelled).ToList();

        var days = Enumerable.Range(0, 14).Select(i => since.AddDays(i)).Select(day =>
        {
            var of = counted.Where(o => o.CreatedAtUtc.Date == day).ToList();
            return new DayPointDto(day.ToString("yyyy-MM-dd"), of.Sum(o => o.Total), of.Count);
        }).ToList();

        var top = counted.SelectMany(o => o.Items).GroupBy(i => i.ProductName)
            .Select(g => new TopProductDto(g.Key, g.Sum(i => i.Quantity), g.Sum(i => i.UnitPrice * i.Quantity)))
            .OrderByDescending(t => t.Revenue).Take(5).ToList();

        var byStatus = orders.GroupBy(o => o.Status.ToString()).Select(g => new StatusCountDto(g.Key, g.Count())).OrderBy(s => s.Status).ToList();
        return new AnalyticsDto(days, top, byStatus);
    }

    private static OrderDto ToDto(Order o)
    {
        var subtotal = o.Items.Sum(i => i.UnitPrice * i.Quantity);
        return new OrderDto(
            o.Id, o.CreatedAtUtc, o.Status.ToString(), o.Total, o.ShippingAddress,
            o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity)).ToList(),
            o.PaymentReference, subtotal, subtotal - o.Total, Timeline(o));
    }

    /// <summary>
    /// Tracking steps derived from the order status. Only the placement time is stored, so the other steps
    /// show whether they were reached, not when.
    /// </summary>
    private static List<TrackingStepDto> Timeline(Order o)
    {
        if (o.Status == OrderStatus.Cancelled)
            return [new("Order placed", true, o.CreatedAtUtc), new("Cancelled", true, null)];
        var rank = (int)o.Status;
        return
        [
            new("Order placed", true, o.CreatedAtUtc),
            new("Payment received", rank >= (int)OrderStatus.Paid, null),
            new("Shipped", rank >= (int)OrderStatus.Shipped, null),
            new("Delivered", rank >= (int)OrderStatus.Delivered, null),
        ];
    }
}
