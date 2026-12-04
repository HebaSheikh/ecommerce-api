using System.Security.Claims;
using System.Text;
using ECommerce.Core.Dtos;
using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Route("api/products/{productId:int}")]
public class ProductExtrasController : ControllerBase
{
    private readonly IReviewService _reviews;
    private readonly IProductService _products;

    public ProductExtrasController(IReviewService reviews, IProductService products)
    {
        _reviews = reviews;
        _products = products;
    }

    [HttpGet("reviews")]
    public async Task<ActionResult<ReviewListDto>> Reviews(int productId)
    {
        int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        return Ok(await _reviews.ListAsync(productId, userId));
    }

    [HttpPut("reviews"), Authorize]
    public async Task<ActionResult<ReviewDto>> Review(int productId, ReviewRequest request) =>
        Ok(await _reviews.UpsertAsync(this.CurrentUserId(), productId, request));

    [HttpDelete("reviews"), Authorize]
    public async Task<IActionResult> DeleteReview(int productId)
    {
        await _reviews.DeleteAsync(this.CurrentUserId(), productId);
        return NoContent();
    }

    /// <summary>
    /// The product image. Seeded demo products have a freely licensed photo (see "Image credits" in the README);
    /// everything else gets a generated SVG illustration made from its name and category.
    /// </summary>
    [HttpGet("image")]
    [ResponseCache(Duration = 3600)]
    public async Task<IActionResult> Image(int productId)
    {
        var p = await _products.GetAsync(productId);
        if (ProductPhotos.TryGet(p.Name, out var jpeg))
            return File(jpeg, "image/jpeg");
        return Content(ProductImage.Render(p), "image/svg+xml", Encoding.UTF8);
    }
}

public static class ProductImage
{
    public static string Render(Product p)
    {
        static int Hash(string s) { unchecked { var h = 17; foreach (var c in s) h = h * 31 + c; return Math.Abs(h); } }
        var hue = Hash(p.Category) % 360;
        var shape = Hash(p.Name) % 3;
        var initials = string.Concat(p.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
        var art = shape switch
        {
            0 => "<circle cx='200' cy='130' r='70' fill='rgba(255,255,255,.25)'/><circle cx='200' cy='130' r='42' fill='rgba(255,255,255,.35)'/>",
            1 => "<rect x='140' y='70' width='120' height='120' rx='24' fill='rgba(255,255,255,.25)'/><rect x='168' y='98' width='64' height='64' rx='14' fill='rgba(255,255,255,.35)'/>",
            _ => "<polygon points='200,60 270,190 130,190' fill='rgba(255,255,255,.3)'/>"
        };
        var safe = System.Net.WebUtility.HtmlEncode(initials);
        return $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 400 260' role='img' aria-label='Illustration for {System.Net.WebUtility.HtmlEncode(p.Name)}'>" +
               $"<defs><linearGradient id='g' x1='0' y1='0' x2='1' y2='1'><stop offset='0' stop-color='hsl({hue},70%,58%)'/><stop offset='1' stop-color='hsl({(hue + 40) % 360},70%,38%)'/></linearGradient></defs>" +
               $"<rect width='400' height='260' fill='url(#g)'/>{art}" +
               $"<text x='200' y='146' text-anchor='middle' font-family='sans-serif' font-size='44' font-weight='700' fill='white'>{safe}</text></svg>";
    }
}

[ApiController]
[Authorize]
[Route("api/wishlist")]
public class WishlistController : ControllerBase
{
    private readonly IWishlistService _wishlist;
    public WishlistController(IWishlistService wishlist) => _wishlist = wishlist;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Product>>> List() => Ok(await _wishlist.ListAsync(this.CurrentUserId()));

    [HttpPut("{productId:int}")]
    public async Task<IActionResult> Add(int productId) { await _wishlist.AddAsync(this.CurrentUserId(), productId); return NoContent(); }

    [HttpDelete("{productId:int}")]
    public async Task<IActionResult> Remove(int productId) { await _wishlist.RemoveAsync(this.CurrentUserId(), productId); return NoContent(); }
}

[ApiController]
[Authorize]
[Route("api/addresses")]
public class AddressesController : ControllerBase
{
    private readonly IAddressService _addresses;
    public AddressesController(IAddressService addresses) => _addresses = addresses;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AddressDto>>> List() => Ok(await _addresses.ListAsync(this.CurrentUserId()));

    [HttpPost]
    public async Task<ActionResult<AddressDto>> Create(AddressRequest request) =>
        StatusCode(StatusCodes.Status201Created, await _addresses.CreateAsync(this.CurrentUserId(), request));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AddressDto>> Update(int id, AddressRequest request) =>
        Ok(await _addresses.UpdateAsync(this.CurrentUserId(), id, request));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) { await _addresses.DeleteAsync(this.CurrentUserId(), id); return NoContent(); }
}

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;
    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    /// <summary>The simulated emails sent to the current user. No real email is ever sent.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> List() => Ok(await _notifications.ListAsync(this.CurrentUserId()));
}
