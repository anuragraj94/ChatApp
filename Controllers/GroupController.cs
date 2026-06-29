using System.Security.Claims;
using ChatConnect.Models;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatConnect.Controllers;

[Authorize]
public class GroupController : Controller
{
    private readonly GroupService _groupService;
    private readonly AuthService _authService;

    public GroupController(GroupService groupService, AuthService authService)
    {
        _groupService = groupService;
        _authService = authService;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var users = await _authService.GetOtherUsersAsync(CurrentUserId);
        return View(new CreateGroupViewModel { AvailableUsers = users });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateGroupViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Name) || model.MemberIds.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Provide a group name and at least one member.");
            model.AvailableUsers = await _authService.GetOtherUsersAsync(CurrentUserId);
            return View(model);
        }

        var group = await _groupService.CreateGroupAsync(model.Name, CurrentUserId, model.MemberIds);
        return RedirectToAction("Chat", new { id = group.Id });
    }

    public async Task<IActionResult> Chat(int id)
    {
        if (!await _groupService.IsMemberAsync(id, CurrentUserId))
            return RedirectToAction("Index", "Home");

        var group = await _groupService.GetByIdAsync(id);
        if (group == null) return RedirectToAction("Index", "Home");

        return View(new GroupChatViewModel
        {
            CurrentUserId = CurrentUserId,
            Group = group,
            Members = await _groupService.GetMembersAsync(id),
            Messages = await _groupService.GetGroupMessagesAsync(id)
        });
    }
}
