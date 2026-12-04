using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IOrderService _orders;

    public AdminController(IOrderService orders) => _orders = orders;

    [HttpGet("summary")]
    public async Task<ActionResult<AdminSummaryDto>> Summary() => Ok(await _orders.SummaryAsync());

    [HttpGet("analytics")]
    public async Task<ActionResult<AnalyticsDto>> Analytics() => Ok(await _orders.AnalyticsAsync());

    [HttpGet("orders")]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> Orders() => Ok(await _orders.ListAllAsync());

    [HttpPut("orders/{id:int}/status")]
    public async Task<ActionResult<OrderDto>> UpdateStatus(int id, UpdateOrderStatusRequest request) =>
        Ok(await _orders.UpdateStatusAsync(id, request.Status));
}
