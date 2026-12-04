using ECommerce.Core.Dtos;
using ECommerce.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Authorize]
[Route("api/cart")]
public class CartController : ControllerBase
{
    private readonly ICartService _cart;

    public CartController(ICartService cart) => _cart = cart;

    [HttpGet]
    public async Task<ActionResult<CartDto>> Get() => Ok(await _cart.GetAsync(this.CurrentUserId()));

    [HttpPost("quote")]
    public async Task<ActionResult<CartDto>> Quote(QuoteRequest request) =>
        Ok(await _cart.QuoteAsync(this.CurrentUserId(), request.CouponCode));

    [HttpPost("items")]
    public async Task<ActionResult<CartDto>> Add(CartItemRequest request) =>
        Ok(await _cart.AddAsync(this.CurrentUserId(), request));

    [HttpPut("items/{productId:int}")]
    public async Task<ActionResult<CartDto>> SetQuantity(int productId, [FromBody] SetQuantityRequest request) =>
        Ok(await _cart.SetQuantityAsync(this.CurrentUserId(), productId, request.Quantity));

    [HttpDelete("items/{productId:int}")]
    public async Task<ActionResult<CartDto>> Remove(int productId) =>
        Ok(await _cart.RemoveAsync(this.CurrentUserId(), productId));
}

public record SetQuantityRequest(int Quantity);
