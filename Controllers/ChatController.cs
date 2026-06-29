using ChatConnect.Models;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatConnect.Controllers;

[Authorize]
public class ChatController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly IChatService _chatService;

    public ChatController(IAuthService authService, IChatService chatService)
    {
        _authService = authService;
        _chatService = chatService;
    }

    public async Task<IActionResult> Index(int id)
    {
        if (id == CurrentUserId) return RedirectToAction("Index", "Home");

        var currentUser = await _authService.GetByIdAsync(CurrentUserId);
        var other = await _authService.GetByIdAsync(id);
        if (currentUser == null || other == null) return RedirectToAction("Index", "Home");

        await _chatService.MarkConversationReadAsync(CurrentUserId, id);
        var messages = await _chatService.GetConversationPageAsync(CurrentUserId, id, 30);
        ViewBag.Contacts = await _authService.GetOtherUsersAsync(CurrentUserId);
        return View(new ChatViewModel
        {
            CurrentUser = currentUser,
            OtherUser = other,
            Messages = messages
        });
    }

    [HttpGet]
    public async Task<IActionResult> Older(int id, int beforeId)
    {
        var messages = await _chatService.GetConversationPageAsync(CurrentUserId, id, 30, beforeId);
        return Json(messages);
    }

    [HttpGet]
    public async Task<IActionResult> Search(int id, string term)
    {
        if (string.IsNullOrWhiteSpace(term)) return Json(Array.Empty<object>());
        var messages = await _chatService.SearchConversationAsync(CurrentUserId, id, term);
        return Json(messages);
    }
}
