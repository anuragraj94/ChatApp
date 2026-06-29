using ChatConnect.Data;
using ChatConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatConnect.Services;

public class ChatService : IChatService
{
    private readonly AppDbContext _db;

    public ChatService(AppDbContext db) => _db = db;

    public async Task<Message> SaveMessageAsync(int senderId, int receiverId, string text)
    {
        var message = new Message
        {
            SenderId = senderId,
            ReceiverId = receiverId,
            Text = text,
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(message);
        await _db.SaveChangesAsync();
        return message;
    }

    public async Task<Message> SaveReplyAsync(int senderId, int receiverId, string text, int replyToId, string preview)
    {
        var message = new Message
        {
            SenderId = senderId,
            ReceiverId = receiverId,
            Text = text,
            ReplyToId = replyToId,
            ReplyPreview = preview,
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(message);
        await _db.SaveChangesAsync();
        return message;
    }

    public async Task<Dictionary<string, int>> ToggleReactionAsync(int messageId, int userId, string emoji)
    {
        var existing = await _db.Reactions
            .FirstOrDefaultAsync(r => r.MessageId == messageId && r.UserId == userId && r.Emoji == emoji);
        if (existing != null) _db.Reactions.Remove(existing);
        else _db.Reactions.Add(new MessageReaction { MessageId = messageId, UserId = userId, Emoji = emoji });
        await _db.SaveChangesAsync();
        return await _db.Reactions
            .Where(r => r.MessageId == messageId)
            .GroupBy(r => r.Emoji)
            .ToDictionaryAsync(g => g.Key, g => g.Count());
    }

    public async Task<Message> SaveSystemMessageAsync(int senderId, int receiverId, string text)
    {
        var message = new Message
        {
            SenderId = senderId,
            ReceiverId = receiverId,
            Text = text,
            SentAt = DateTime.UtcNow,
            IsSystem = true
        };
        _db.Messages.Add(message);
        await _db.SaveChangesAsync();
        return message;
    }

    public async Task<Message> SaveAttachmentAsync(int senderId, int receiverId, string type,
        string text, string? url, string? name)
    {
        var message = new Message
        {
            SenderId = senderId,
            ReceiverId = receiverId,
            Text = text,
            MessageType = type,
            AttachmentUrl = url,
            AttachmentName = name,
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(message);
        await _db.SaveChangesAsync();
        return message;
    }

    public async Task<List<Message>> GetConversationAsync(int userA, int userB)
    {
        return await _db.Messages
            .Where(m => (m.SenderId == userA && m.ReceiverId == userB) ||
                        (m.SenderId == userB && m.ReceiverId == userA))
            .OrderBy(m => m.SentAt)
            .ToListAsync();
    }

    private IQueryable<Message> Conversation(int userA, int userB) =>
        _db.Messages.Where(m =>
            (m.SenderId == userA && m.ReceiverId == userB) ||
            (m.SenderId == userB && m.ReceiverId == userA));

    public async Task<List<Message>> GetConversationPageAsync(int userA, int userB, int take, int? beforeId = null)
    {
        var query = Conversation(userA, userB);
        if (beforeId is int id) query = query.Where(m => m.Id < id);
        var page = await query.OrderByDescending(m => m.Id).Take(take).ToListAsync();
        page.Reverse();
        return page;
    }

    public async Task<List<Message>> SearchConversationAsync(int userA, int userB, string term)
    {
        term = term.Trim();
        if (term.Length == 0) return new();
        return await Conversation(userA, userB)
            .Where(m => !m.IsDeleted && m.Text.Contains(term))
            .OrderBy(m => m.SentAt)
            .ToListAsync();
    }

    public async Task<List<Message>> SearchAllAsync(int userId, string term)
    {
        term = term.Trim();
        if (term.Length == 0) return new();
        return await _db.Messages
            .Where(m => m.GroupId == null && !m.IsDeleted && m.Text.Contains(term) &&
                        (m.SenderId == userId || m.ReceiverId == userId))
            .OrderByDescending(m => m.SentAt)
            .Take(50)
            .ToListAsync();
    }

    public async Task<List<int>> MarkConversationReadAsync(int readerId, int otherId)
    {
        var unread = await _db.Messages
            .Where(m => m.SenderId == otherId && m.ReceiverId == readerId && !m.IsRead)
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var m in unread)
        {
            m.IsRead = true;
            m.ReadAt = now;
            if (!m.IsDelivered) { m.IsDelivered = true; m.DeliveredAt = now; }
        }
        if (unread.Count > 0) await _db.SaveChangesAsync();
        return unread.Select(m => m.Id).ToList();
    }

    public async Task<int> GetUnreadCountAsync(int userId, int fromUserId)
    {
        return await _db.Messages.CountAsync(m =>
            m.SenderId == fromUserId && m.ReceiverId == userId && !m.IsRead);
    }

    public async Task<Dictionary<int, ContactSummary>> GetContactSummariesAsync(int userId)
    {
        var msgs = await _db.Messages
            .Where(m => m.GroupId == null && (m.SenderId == userId || m.ReceiverId == userId))
            .ToListAsync();
        return msgs
            .GroupBy(m => m.SenderId == userId ? m.ReceiverId : m.SenderId)
            .ToDictionary(g => g.Key, g =>
            {
                var last = g.OrderByDescending(m => m.SentAt).First();
                return new ContactSummary
                {
                    UnreadCount = g.Count(m => m.SenderId == g.Key && m.ReceiverId == userId && !m.IsRead),
                    LastMessagePreview = last.IsDeleted ? "Message deleted" :
                        last.MessageType == MessageTypes.Text ? last.Text : $"[{last.MessageType}]",
                    LastMessageAt = last.SentAt
                };
            });
    }

    public async Task<Message?> EditMessageAsync(int messageId, int userId, string text)
    {
        var msg = await _db.Messages.FirstOrDefaultAsync(m => m.Id == messageId);
        if (msg == null || msg.SenderId != userId || msg.IsDeleted || msg.IsSystem) return null;
        msg.Text = text.Trim();
        msg.IsEdited = true;
        msg.EditedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return msg;
    }

    public async Task<Message?> DeleteMessageAsync(int messageId, int userId)
    {
        var msg = await _db.Messages.FirstOrDefaultAsync(m => m.Id == messageId);
        if (msg == null || msg.SenderId != userId || msg.IsSystem) return null;
        msg.IsDeleted = true;
        msg.Text = string.Empty;
        msg.AttachmentUrl = null;
        msg.AttachmentName = null;
        await _db.SaveChangesAsync();
        return msg;
    }

    public async Task<Message?> ForwardMessageAsync(int messageId, int senderId, int receiverId)
    {
        var src = await _db.Messages.FirstOrDefaultAsync(m => m.Id == messageId && !m.IsDeleted);
        if (src == null) return null;
        var copy = new Message
        {
            SenderId = senderId,
            ReceiverId = receiverId,
            Text = src.Text,
            MessageType = src.MessageType,
            AttachmentUrl = src.AttachmentUrl,
            AttachmentName = src.AttachmentName,
            IsForwarded = true,
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(copy);
        await _db.SaveChangesAsync();
        return copy;
    }

    public async Task<bool> TogglePinAsync(int messageId, int userId)
    {
        var msg = await _db.Messages.FirstOrDefaultAsync(m => m.Id == messageId);
        if (msg == null || (msg.SenderId != userId && msg.ReceiverId != userId)) return false;
        msg.IsPinned = !msg.IsPinned;
        await _db.SaveChangesAsync();
        return msg.IsPinned;
    }

    public async Task<bool> ToggleStarAsync(int messageId, int userId)
    {
        var existing = await _db.Stars.FirstOrDefaultAsync(s => s.MessageId == messageId && s.UserId == userId);
        if (existing != null) { _db.Stars.Remove(existing); await _db.SaveChangesAsync(); return false; }
        _db.Stars.Add(new StarredMessage { MessageId = messageId, UserId = userId });
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<List<Message>> GetStarredAsync(int userId)
    {
        var ids = await _db.Stars.Where(s => s.UserId == userId).Select(s => s.MessageId).ToListAsync();
        return await _db.Messages.Where(m => ids.Contains(m.Id) && !m.IsDeleted)
            .OrderByDescending(m => m.SentAt).ToListAsync();
    }

    public async Task<bool> ToggleBlockAsync(int blockerId, int blockedId)
    {
        var existing = await _db.Blocks.FirstOrDefaultAsync(b => b.BlockerId == blockerId && b.BlockedId == blockedId);
        if (existing != null) { _db.Blocks.Remove(existing); await _db.SaveChangesAsync(); return false; }
        _db.Blocks.Add(new UserBlock { BlockerId = blockerId, BlockedId = blockedId });
        await _db.SaveChangesAsync();
        return true;
    }

    public Task<bool> IsBlockedAsync(int userA, int userB) =>
        _db.Blocks.AnyAsync(b => (b.BlockerId == userA && b.BlockedId == userB) ||
                                 (b.BlockerId == userB && b.BlockedId == userA));

    public async Task<List<int>> MarkDeliveredAsync(int receiverId, int senderId)
    {
        var undelivered = await _db.Messages
            .Where(m => m.SenderId == senderId && m.ReceiverId == receiverId && !m.IsDelivered)
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var m in undelivered) { m.IsDelivered = true; m.DeliveredAt = now; }
        if (undelivered.Count > 0) await _db.SaveChangesAsync();
        return undelivered.Select(m => m.Id).ToList();
    }
}
