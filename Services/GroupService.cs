using ChatConnect.Data;
using ChatConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatConnect.Services;

public class GroupService
{
    private readonly AppDbContext _db;

    public GroupService(AppDbContext db) => _db = db;

    public async Task<Group> CreateGroupAsync(string name, int creatorId, IEnumerable<int> memberIds)
    {
        var group = new Group
        {
            Name = name.Trim(),
            CreatorId = creatorId,
            CreatedAt = DateTime.UtcNow
        };
        _db.Groups.Add(group);
        await _db.SaveChangesAsync();

        var ids = memberIds.Append(creatorId).Distinct();
        foreach (var uid in ids)
            _db.GroupMembers.Add(new GroupMember { GroupId = group.Id, UserId = uid });
        await _db.SaveChangesAsync();
        return group;
    }

    public async Task<List<Group>> GetUserGroupsAsync(int userId)
    {
        var groupIds = await _db.GroupMembers
            .Where(m => m.UserId == userId)
            .Select(m => m.GroupId)
            .ToListAsync();
        return await _db.Groups
            .Where(g => groupIds.Contains(g.Id))
            .OrderBy(g => g.Name)
            .ToListAsync();
    }

    public Task<bool> IsMemberAsync(int groupId, int userId) =>
        _db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId);

    public Task<Group?> GetByIdAsync(int groupId) =>
        _db.Groups.FirstOrDefaultAsync(g => g.Id == groupId);

    public async Task<List<int>> GetMemberIdsAsync(int groupId) =>
        await _db.GroupMembers.Where(m => m.GroupId == groupId).Select(m => m.UserId).ToListAsync();

    public async Task<List<User>> GetMembersAsync(int groupId)
    {
        var ids = await GetMemberIdsAsync(groupId);
        return await _db.Users.Where(u => ids.Contains(u.Id)).OrderBy(u => u.Email).ToListAsync();
    }

    public async Task<Message> SaveGroupMessageAsync(int groupId, int senderId, string text)
    {
        var msg = new Message
        {
            SenderId = senderId,
            GroupId = groupId,
            Text = text,
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(msg);
        await _db.SaveChangesAsync();
        return msg;
    }

    public async Task<Message> SaveGroupAttachmentAsync(int groupId, int senderId, string type,
        string text, string? url, string? name)
    {
        var msg = new Message
        {
            SenderId = senderId,
            GroupId = groupId,
            Text = text,
            MessageType = type,
            AttachmentUrl = url,
            AttachmentName = name,
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(msg);
        await _db.SaveChangesAsync();
        return msg;
    }

    public Task<List<Message>> GetGroupMessagesAsync(int groupId) =>
        _db.Messages.Where(m => m.GroupId == groupId).OrderBy(m => m.SentAt).ToListAsync();
}