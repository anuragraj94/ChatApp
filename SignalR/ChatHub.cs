using System.Security.Claims;
using ChatConnect.Models;
using ChatConnect.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ChatConnect.SignalR;

[Authorize]
public class ChatHub : Hub
{
    private readonly IChatService _chatService;
    private readonly ICallService _callService;
    private readonly IAuthService _authService;
    private readonly IGroupService _groupService;
    private readonly IConnectionManager _connections;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(IChatService chatService, ICallService callService,
                   IAuthService authService, IGroupService groupService,
                   IConnectionManager connections, ILogger<ChatHub> logger)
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

    public async Task SendReply(int receiverId, string text, int replyToId, string preview)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (receiverId <= 0) throw new HubException("Invalid recipient.");
        text = text.Trim();
        if (text.Length > 2000) text = text[..2000];
        var msg = await _chatService.SaveReplyAsync(UserId, receiverId, text, replyToId, preview ?? "");
        await Clients.User(receiverId.ToString()).SendAsync("ReceiveMessage", msg);
        await Clients.Caller.SendAsync("ReceiveMessage", msg);
    }

    public async Task React(int messageId, int otherId, string emoji)
    {
        var counts = await _chatService.ToggleReactionAsync(messageId, UserId, emoji);
        await Clients.User(otherId.ToString()).SendAsync("ReactionUpdated", messageId, counts);
        await Clients.Caller.SendAsync("ReactionUpdated", messageId, counts);
    }

    public async Task SendAttachment(int receiverId, string type, string text, string? url, string? name)
    {
        if (receiverId <= 0) throw new HubException("Invalid recipient.");
        if (type is not ("file" or "image" or "contact" or "voice")) throw new HubException("Invalid attachment type.");
        var msg = await _chatService.SaveAttachmentAsync(UserId, receiverId, type, text ?? "", url, name);
        await Clients.User(receiverId.ToString()).SendAsync("ReceiveMessage", msg);
        await Clients.Caller.SendAsync("ReceiveMessage", msg);
    }

    public async Task ForwardMessage(int messageId, int receiverId)
    {
        var msg = await _chatService.ForwardMessageAsync(messageId, UserId, receiverId);
        if (msg == null) throw new HubException("Cannot forward this message.");
        await Clients.User(receiverId.ToString()).SendAsync("ReceiveMessage", msg);
        await Clients.Caller.SendAsync("ReceiveMessage", msg);
    }

    public async Task PinMessage(int messageId, int otherId)
    {
        var pinned = await _chatService.TogglePinAsync(messageId, UserId);
        await Clients.User(otherId.ToString()).SendAsync("MessagePinned", messageId, pinned);
        await Clients.Caller.SendAsync("MessagePinned", messageId, pinned);
    }

    public async Task StarMessage(int messageId)
    {
        var starred = await _chatService.ToggleStarAsync(messageId, UserId);
        await Clients.Caller.SendAsync("MessageStarred", messageId, starred);
    }

    public async Task MarkDelivered(int otherId)
    {
        var ids = await _chatService.MarkDeliveredAsync(UserId, otherId);
        if (ids.Count > 0)
            await Clients.User(otherId.ToString()).SendAsync("MessagesDelivered", UserId, ids);
    }

    // ---- Typing indicator ----
    public Task Typing(int receiverId, bool isTyping) =>
        Clients.User(receiverId.ToString()).SendAsync("TypingState", UserId, isTyping);

    // ---- Read receipts ----
    public async Task MarkRead(int otherId)
    {
        var ids = await _chatService.MarkConversationReadAsync(UserId, otherId);
        if (ids.Count > 0)
            await Clients.User(otherId.ToString()).SendAsync("MessagesRead", UserId, ids);
    }

    // ---- Edit / delete ----
    public async Task EditMessage(int messageId, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var msg = await _chatService.EditMessageAsync(messageId, UserId, text.Trim());
        if (msg == null) throw new HubException("You can't edit this message.");
        await Clients.User(msg.ReceiverId.ToString()).SendAsync("MessageEdited", msg);
        await Clients.Caller.SendAsync("MessageEdited", msg);
    }

    public async Task DeleteMessage(int messageId)
    {
        var msg = await _chatService.DeleteMessageAsync(messageId, UserId);
        if (msg == null) throw new HubException("You can't delete this message.");
        await Clients.User(msg.ReceiverId.ToString()).SendAsync("MessageDeleted", msg.Id);
        await Clients.Caller.SendAsync("MessageDeleted", msg.Id);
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
        if (type is not ("file" or "image" or "contact" or "voice")) throw new HubException("Invalid attachment type.");
        if (!await _groupService.IsMemberAsync(groupId, UserId))
            throw new HubException("You are not a member of this group.");
        var msg = await _groupService.SaveGroupAttachmentAsync(groupId, UserId, type, text ?? "", url, name);
        await Clients.Group(GroupName(groupId)).SendAsync("ReceiveGroupMessage", msg, UserEmail);
    }

    public async Task GroupTyping(int groupId, bool isTyping)
    {
        if (!await _groupService.IsMemberAsync(groupId, UserId)) return;
        await Clients.OthersInGroup(GroupName(groupId)).SendAsync("GroupTypingState", groupId, UserEmail, isTyping);
    }

    public async Task EditGroupMessage(int groupId, int messageId, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var msg = await _groupService.EditGroupMessageAsync(messageId, UserId, text.Trim());
        if (msg == null) throw new HubException("You can't edit this message.");
        await Clients.Group(GroupName(groupId)).SendAsync("GroupMessageEdited", msg);
    }

    public async Task DeleteGroupMessage(int groupId, int messageId)
    {
        var msg = await _groupService.DeleteGroupMessageAsync(messageId, UserId);
        if (msg == null) throw new HubException("You can't delete this message.");
        await Clients.Group(GroupName(groupId)).SendAsync("GroupMessageDeleted", msg.Id);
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
