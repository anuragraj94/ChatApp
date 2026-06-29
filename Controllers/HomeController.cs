using System.Diagnostics;
using System.Security.Claims;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ChatConnect.Models;

namespace ChatConnect.Controllers;

[Authorize]
public class HomeController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly IGroupService _groupService;
    private readonly IChatService _chatService;

    public HomeController(IAuthService authService, IGroupService groupService, IChatService chatService)
    {
        _authService = authService;
        _groupService = groupService;
        _chatService = chatService;
    }
    public async Task<IActionResult> Index()
    {
        var users = await _authService.GetOtherUsersAsync(CurrentUserId);
        var summaries = await _chatService.GetContactSummariesAsync(CurrentUserId);
        foreach (var u in users)
        {
            if (summaries.TryGetValue(u.Id, out var s))
            {
                u.UnreadCount = s.UnreadCount;
                u.LastMessagePreview = s.LastMessagePreview;
                u.LastMessageAt = s.LastMessageAt;
            }
        }
        users = users
            .OrderByDescending(u => u.LastMessageAt ?? DateTime.MinValue)
            .ThenBy(u => u.Email)
            .ToList();
        ViewBag.CurrentEmail = User.FindFirstValue(ClaimTypes.Email);
        ViewBag.Groups = await _groupService.GetUserGroupsAsync(CurrentUserId);
        return View(users);
    }

    [HttpGet]
    public async Task<IActionResult> Search(string term)
    {
        if (string.IsNullOrWhiteSpace(term)) return Json(Array.Empty<object>());
        var msgs = await _chatService.SearchAllAsync(CurrentUserId, term);
        var result = msgs.Select(m => new
        {
            otherId = m.SenderId == CurrentUserId ? m.ReceiverId : m.SenderId,
            m.Text,
            m.SentAt,
            mine = m.SenderId == CurrentUserId
        });
        return Json(result);
    }

    public async Task<IActionResult> Profile()
    {
        var user = await _authService.GetByIdAsync(CurrentUserId);
        return View(user);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(string displayName)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
            await _authService.UpdateDisplayNameAsync(CurrentUserId, displayName);
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Avatar(string url)
    {
        if (!string.IsNullOrWhiteSpace(url))
            await _authService.UpdateAvatarAsync(CurrentUserId, url);
        return RedirectToAction(nameof(Profile));
    }

    public async Task<IActionResult> Starred()
    {
        ViewBag.CurrentEmail = User.FindFirstValue(ClaimTypes.Email);
        return View(await _chatService.GetStarredAsync(CurrentUserId));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Block(int userId)
    {
        var blocked = await _chatService.ToggleBlockAsync(CurrentUserId, userId);
        return Json(new { blocked });
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
