using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Route("api/products")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _products;

    public ProductsController(IProductService products) => _products = products;

    [HttpGet]
    public async Task<ActionResult<PagedResult<Product>>> Search([FromQuery] ProductQuery query) =>
        Ok(await _products.SearchAsync(query));

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> Categories() => Ok(await _products.CategoriesAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Product>> Get(int id) => Ok(await _products.GetAsync(id));

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<Product>> Create(ProductRequest request)
    {
        var product = await _products.CreateAsync(request);
        return CreatedAtAction(nameof(Get), new { id = product.Id }, product);
    }

    [HttpPut("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<Product>> Update(int id, ProductRequest request) =>
        Ok(await _products.UpdateAsync(id, request));

    [HttpDelete("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        await _products.DeleteAsync(id);
        return NoContent();
    }
}
