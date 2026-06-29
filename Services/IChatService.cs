using ChatConnect.Models;

namespace ChatConnect.Services;

public interface IChatService
{
    Task<Message> SaveMessageAsync(int senderId, int receiverId, string text);
    Task<Message> SaveReplyAsync(int senderId, int receiverId, string text, int replyToId, string preview);
    Task<Dictionary<string, int>> ToggleReactionAsync(int messageId, int userId, string emoji);
    Task<Message> SaveSystemMessageAsync(int senderId, int receiverId, string text);
    Task<Message> SaveAttachmentAsync(int senderId, int receiverId, string type, string text, string? url, string? name);
    Task<List<Message>> GetConversationAsync(int userA, int userB);
    Task<List<Message>> GetConversationPageAsync(int userA, int userB, int take, int? beforeId = null);
    Task<List<Message>> SearchConversationAsync(int userA, int userB, string term);
    Task<List<Message>> SearchAllAsync(int userId, string term);
    Task<List<int>> MarkConversationReadAsync(int readerId, int otherId);
    Task<int> GetUnreadCountAsync(int userId, int fromUserId);
    Task<Dictionary<int, ContactSummary>> GetContactSummariesAsync(int userId);
    Task<Message?> EditMessageAsync(int messageId, int userId, string text);
    Task<Message?> DeleteMessageAsync(int messageId, int userId);
    Task<Message?> ForwardMessageAsync(int messageId, int senderId, int receiverId);
    Task<bool> TogglePinAsync(int messageId, int userId);
    Task<bool> ToggleStarAsync(int messageId, int userId);
    Task<List<Message>> GetStarredAsync(int userId);
    Task<bool> ToggleBlockAsync(int blockerId, int blockedId);
    Task<bool> IsBlockedAsync(int userA, int userB);
    Task<List<int>> MarkDeliveredAsync(int receiverId, int senderId);
}
