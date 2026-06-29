using ChatConnect.Models;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatConnect.Controllers;

[Authorize]
public class GroupController : AppControllerBase
{
    private readonly IGroupService _groupService;
    private readonly IAuthService _authService;

    public GroupController(IGroupService groupService, IAuthService authService)
    {
        _groupService = groupService;
        _authService = authService;
    }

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

        var members = await _groupService.GetMembersAsync(id);
        var memberIds = members.Select(m => m.Id).ToHashSet();
        var others = await _authService.GetOtherUsersAsync(CurrentUserId);
        return View(new GroupChatViewModel
        {
            CurrentUserId = CurrentUserId,
            Group = group,
            Members = members,
            Messages = await _groupService.GetGroupMessagesPageAsync(id, 30),
            IsAdmin = group.CreatorId == CurrentUserId,
            AvailableUsers = others.Where(u => !memberIds.Contains(u.Id)).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Older(int id, int beforeId)
    {
        if (!await _groupService.IsMemberAsync(id, CurrentUserId)) return Forbid();
        return Json(await _groupService.GetGroupMessagesPageAsync(id, 30, beforeId));
    }

    [HttpGet]
    public async Task<IActionResult> Search(int id, string term)
    {
        if (!await _groupService.IsMemberAsync(id, CurrentUserId)) return Forbid();
        if (string.IsNullOrWhiteSpace(term)) return Json(Array.Empty<object>());
        return Json(await _groupService.SearchGroupMessagesAsync(id, term));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Leave(int id)
    {
        if (await _groupService.IsMemberAsync(id, CurrentUserId))
            await _groupService.RemoveMemberAsync(id, CurrentUserId);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMembers(int id, List<int> memberIds)
    {
        if (await _groupService.IsAdminAsync(id, CurrentUserId) && memberIds.Count > 0)
            await _groupService.AddMembersAsync(id, memberIds);
        return RedirectToAction("Chat", new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int id, int userId)
    {
        if (await _groupService.IsAdminAsync(id, CurrentUserId) && userId != CurrentUserId)
            await _groupService.RemoveMemberAsync(id, userId);
        return RedirectToAction("Chat", new { id });
    }
}
