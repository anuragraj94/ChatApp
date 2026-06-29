using ChatConnect.Data;
using ChatConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatConnect.Services;

public class GroupService : IGroupService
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

    public Task<bool> IsAdminAsync(int groupId, int userId) =>
        _db.Groups.AnyAsync(g => g.Id == groupId && g.CreatorId == userId);

    public async Task AddMembersAsync(int groupId, IEnumerable<int> userIds)
    {
        foreach (var uid in userIds.Distinct())
        {
            if (!await _db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == uid))
                _db.GroupMembers.Add(new GroupMember { GroupId = groupId, UserId = uid });
        }
        await _db.SaveChangesAsync();
    }

    public async Task RemoveMemberAsync(int groupId, int userId)
    {
        var m = await _db.GroupMembers.FirstOrDefaultAsync(x => x.GroupId == groupId && x.UserId == userId);
        if (m != null) { _db.GroupMembers.Remove(m); await _db.SaveChangesAsync(); }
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

    public async Task<List<Message>> GetGroupMessagesPageAsync(int groupId, int take, int? beforeId = null)
    {
        var query = _db.Messages.Where(m => m.GroupId == groupId);
        if (beforeId is int id) query = query.Where(m => m.Id < id);
        var page = await query.OrderByDescending(m => m.Id).Take(take).ToListAsync();
        page.Reverse();
        return page;
    }

    public async Task<List<Message>> SearchGroupMessagesAsync(int groupId, string term)
    {
        term = term.Trim();
        if (term.Length == 0) return new();
        return await _db.Messages
            .Where(m => m.GroupId == groupId && !m.IsDeleted && m.Text.Contains(term))
            .OrderBy(m => m.SentAt)
            .ToListAsync();
    }

    public async Task<Message?> EditGroupMessageAsync(int messageId, int userId, string text)
    {
        var msg = await _db.Messages.FirstOrDefaultAsync(m => m.Id == messageId);
        if (msg == null || msg.SenderId != userId || msg.IsDeleted || msg.IsSystem) return null;
        msg.Text = text.Trim();
        msg.IsEdited = true;
        msg.EditedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return msg;
    }

    public async Task<Message?> DeleteGroupMessageAsync(int messageId, int userId)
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
}