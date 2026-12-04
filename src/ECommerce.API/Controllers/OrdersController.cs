using ECommerce.Core.Dtos;
using ECommerce.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orders;

    public OrdersController(IOrderService orders) => _orders = orders;

    /// <summary>Turns the current cart into an order and reduces stock.</summary>
    [HttpPost("checkout")]
    public async Task<ActionResult<OrderDto>> Checkout(CheckoutRequest request)
    {
        var order = await _orders.CheckoutAsync(this.CurrentUserId(), request);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> List() =>
        Ok(await _orders.ListForUserAsync(this.CurrentUserId()));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDto>> Get(int id) =>
        Ok(await _orders.GetForUserAsync(this.CurrentUserId(), id));

    /// <summary>
    /// Pays a pending order through the configured payment provider. The only provider in this
    /// repository is a simulation: no money moves. Token "tok_decline" is declined, anything else succeeds.
    /// </summary>
    [HttpPost("{id:int}/pay")]
    public async Task<ActionResult<OrderDto>> Pay(int id, PayRequest request) =>
        Ok(await _orders.PayAsync(this.CurrentUserId(), id, request.PaymentToken));
}
