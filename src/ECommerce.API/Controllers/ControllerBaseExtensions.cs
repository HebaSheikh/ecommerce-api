using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

public static class ControllerBaseExtensions
{
    public static int CurrentUserId(this ControllerBase controller) =>
        int.Parse(controller.User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? throw new InvalidOperationException("Missing user id claim."));
}
