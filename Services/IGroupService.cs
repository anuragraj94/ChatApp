using ChatConnect.Models;

namespace ChatConnect.Services;

public interface IGroupService
{
    Task<Group> CreateGroupAsync(string name, int creatorId, IEnumerable<int> memberIds);
    Task<List<Group>> GetUserGroupsAsync(int userId);
    Task<bool> IsMemberAsync(int groupId, int userId);
    Task<Group?> GetByIdAsync(int groupId);
    Task<List<int>> GetMemberIdsAsync(int groupId);
    Task<List<User>> GetMembersAsync(int groupId);
    Task<bool> IsAdminAsync(int groupId, int userId);
    Task AddMembersAsync(int groupId, IEnumerable<int> userIds);
    Task RemoveMemberAsync(int groupId, int userId);
    Task<Message> SaveGroupMessageAsync(int groupId, int senderId, string text);
    Task<Message> SaveGroupAttachmentAsync(int groupId, int senderId, string type, string text, string? url, string? name);
    Task<List<Message>> GetGroupMessagesAsync(int groupId);
    Task<List<Message>> GetGroupMessagesPageAsync(int groupId, int take, int? beforeId = null);
    Task<List<Message>> SearchGroupMessagesAsync(int groupId, string term);
    Task<Message?> EditGroupMessageAsync(int messageId, int userId, string text);
    Task<Message?> DeleteGroupMessageAsync(int messageId, int userId);
}
