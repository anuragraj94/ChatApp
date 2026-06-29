using System.Diagnostics;
using System.Security.Claims;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ChatConnect.Models;

namespace ChatConnect.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly AuthService _authService;
    private readonly GroupService _groupService;

    public HomeController(AuthService authService, GroupService groupService)
    {
        _authService = authService;
        _groupService = groupService;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var users = await _authService.GetOtherUsersAsync(CurrentUserId);
        ViewBag.CurrentEmail = User.FindFirstValue(ClaimTypes.Email);
        ViewBag.Groups = await _groupService.GetUserGroupsAsync(CurrentUserId);
        return View(users);
    }

    public async Task<IActionResult> Profile()
    {
        var user = await _authService.GetByIdAsync(CurrentUserId);
        return View(user);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
