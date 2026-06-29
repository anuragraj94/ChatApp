using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace ChatConnect.Controllers;

/// <summary>
/// Base controller exposing the authenticated user's id.
/// </summary>
public abstract class AppControllerBase : Controller
{
    protected int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
