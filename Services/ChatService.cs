using ChatConnect.Data;
using ChatConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatConnect.Services;

public class ChatService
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
}
