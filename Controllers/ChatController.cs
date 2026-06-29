using System.Security.Claims;
using ChatConnect.Models;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatConnect.Controllers;

[Authorize]
public class ChatController : Controller
{
    private readonly AuthService _authService;
    private readonly ChatService _chatService;

    public ChatController(AuthService authService, ChatService chatService)
    {
        _authService = authService;
        _chatService = chatService;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index(int id)
    {
        if (id == CurrentUserId) return RedirectToAction("Index", "Home");

        var currentUser = await _authService.GetByIdAsync(CurrentUserId);
        var other = await _authService.GetByIdAsync(id);
        if (currentUser == null || other == null) return RedirectToAction("Index", "Home");

        var messages = await _chatService.GetConversationAsync(CurrentUserId, id);
        ViewBag.Contacts = await _authService.GetOtherUsersAsync(CurrentUserId);
        return View(new ChatViewModel
        {
            CurrentUser = currentUser,
            OtherUser = other,
            Messages = messages
        });
    }
}
