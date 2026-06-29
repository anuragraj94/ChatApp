using System.Security.Claims;
using ChatConnect.Models;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ChatConnect.SignalR;

[Authorize]
public class ChatHub : Hub
{
    private readonly ChatService _chatService;
    private readonly CallService _callService;
    private readonly AuthService _authService;
    private readonly GroupService _groupService;
    private readonly ConnectionManager _connections;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(ChatService chatService, CallService callService,
                   AuthService authService, GroupService groupService,
                   ConnectionManager connections, ILogger<ChatHub> logger)
    {
        _chatService = chatService;
        _callService = callService;
        _authService = authService;
        _groupService = groupService;
        _connections = connections;
        _logger = logger;
    }

    private int UserId
    {
        get
        {
            var raw = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(raw, out var id))
                throw new HubException("Your session is invalid. Please sign in again.");
            return id;
        }
    }

    private string UserEmail =>
        Context.User!.FindFirstValue(ClaimTypes.Email) ?? string.Empty;

    public override async Task OnConnectedAsync()
    {
        try
        {
            bool first = _connections.Add(UserId, Context.ConnectionId);
            if (first)
            {
                await _authService.SetPresenceAsync(UserId, true);
                await Clients.Others.SendAsync("PresenceUpdated", UserId, true, DateTime.UtcNow);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during connect for {Connection}", Context.ConnectionId);
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        try
        {
            bool last = _connections.Remove(UserId, Context.ConnectionId);
            if (last)
            {
                await _authService.SetPresenceAsync(UserId, false);
                await Clients.Others.SendAsync("PresenceUpdated", UserId, false, DateTime.UtcNow);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during disconnect for {Connection}", Context.ConnectionId);
        }
        await base.OnDisconnectedAsync(exception);
    }

    // ---- Chat ----
    public async Task SendMessage(int receiverId, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (receiverId <= 0) throw new HubException("Invalid recipient.");
        text = text.Trim();
        if (text.Length > 2000) text = text[..2000];
        var msg = await _chatService.SaveMessageAsync(UserId, receiverId, text);

        await Clients.User(receiverId.ToString()).SendAsync("ReceiveMessage", msg);
        await Clients.Caller.SendAsync("ReceiveMessage", msg);
    }

    public async Task SendAttachment(int receiverId, string type, string text, string? url, string? name)
    {
        if (receiverId <= 0) throw new HubException("Invalid recipient.");
        if (type is not ("file" or "image" or "contact")) throw new HubException("Invalid attachment type.");
        var msg = await _chatService.SaveAttachmentAsync(UserId, receiverId, type, text ?? "", url, name);
        await Clients.User(receiverId.ToString()).SendAsync("ReceiveMessage", msg);
        await Clients.Caller.SendAsync("ReceiveMessage", msg);
    }

    // ---- Call signaling ----
    public async Task StartCall(int receiverId, bool isVideo)
    {
        var call = await _callService.StartCallAsync(UserId, receiverId);
        await Clients.User(receiverId.ToString())
            .SendAsync("IncomingCall", call.Id, UserId, UserEmail, isVideo);
    }

    public async Task AcceptCall(int callId, int callerId)
    {
        await _callService.UpdateStatusAsync(callId, CallStatus.Accepted);
        await Clients.User(callerId.ToString()).SendAsync("CallAccepted", callId, UserId);
    }

    public async Task RejectCall(int callId, int callerId)
    {
        await _callService.UpdateStatusAsync(callId, CallStatus.Rejected);
        await Clients.User(callerId.ToString()).SendAsync("CallRejected", callId);
    }

    public async Task HangUp(int callId, int otherUserId)
    {
        await _callService.UpdateStatusAsync(callId, CallStatus.Ended);
        await Clients.User(otherUserId.ToString()).SendAsync("CallEnded", callId);
    }

    public async Task LogCall(int otherUserId, string text)
    {
        var msg = await _chatService.SaveSystemMessageAsync(UserId, otherUserId, text);
        await Clients.User(otherUserId.ToString()).SendAsync("ReceiveMessage", msg);
        await Clients.Caller.SendAsync("ReceiveMessage", msg);
    }

    // ---- Group chat ----
    public async Task JoinGroup(int groupId)
    {
        if (!await _groupService.IsMemberAsync(groupId, UserId))
            throw new HubException("You are not a member of this group.");
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(groupId));
    }

    public async Task SendGroupMessage(int groupId, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!await _groupService.IsMemberAsync(groupId, UserId))
            throw new HubException("You are not a member of this group.");
        text = text.Trim();
        if (text.Length > 2000) text = text[..2000];
        var msg = await _groupService.SaveGroupMessageAsync(groupId, UserId, text);
        await Clients.Group(GroupName(groupId)).SendAsync("ReceiveGroupMessage", msg, UserEmail);
    }

    public async Task SendGroupAttachment(int groupId, string type, string text, string? url, string? name)
    {
        if (type is not ("file" or "image" or "contact")) throw new HubException("Invalid attachment type.");
        if (!await _groupService.IsMemberAsync(groupId, UserId))
            throw new HubException("You are not a member of this group.");
        var msg = await _groupService.SaveGroupAttachmentAsync(groupId, UserId, type, text ?? "", url, name);
        await Clients.Group(GroupName(groupId)).SendAsync("ReceiveGroupMessage", msg, UserEmail);
    }

    private static string GroupName(int groupId) => $"group-{groupId}";

    // ---- WebRTC signaling relay ----
    public Task SendOffer(int receiverId, string offer) =>
        Clients.User(receiverId.ToString()).SendAsync("ReceiveOffer", UserId, offer);

    public Task SendAnswer(int receiverId, string answer) =>
        Clients.User(receiverId.ToString()).SendAsync("ReceiveAnswer", UserId, answer);

    public Task SendIceCandidate(int receiverId, string candidate) =>
        Clients.User(receiverId.ToString()).SendAsync("ReceiveIceCandidate", UserId, candidate);
}
