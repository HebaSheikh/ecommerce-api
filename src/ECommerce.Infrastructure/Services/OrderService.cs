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

    public OrderService(ECommerceDbContext db, IPaymentProvider payments)
    {
        _db = db;
        _payments = payments;
    }

    public async Task<OrderDto> CheckoutAsync(int userId, CheckoutRequest request)
    {
        var cart = await _db.CartItems.Include(c => c.Product).Where(c => c.UserId == userId).ToListAsync();
        if (cart.Count == 0) throw new ServiceException("Your cart is empty.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        var order = new Order
        {
            UserId = userId,
            CreatedAtUtc = DateTime.UtcNow,
            ShippingAddress = request.ShippingAddress.Trim(),
            Status = OrderStatus.Pending
        };

        foreach (var line in cart)
        {
            var product = line.Product!;
            if (line.Quantity > product.Stock)
                throw new ServiceException($"Not enough stock for '{product.Name}' (available: {product.Stock}).", 409);

            product.Stock -= line.Quantity;
            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = line.Quantity
            });
        }

        order.Total = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        _db.Orders.Add(order);
        _db.CartItems.RemoveRange(cart);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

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

    private static OrderDto ToDto(Order o) => new(
        o.Id, o.CreatedAtUtc, o.Status.ToString(), o.Total, o.ShippingAddress,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity)).ToList(),
        o.PaymentReference);
}
