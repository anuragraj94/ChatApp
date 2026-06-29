using ChatConnect.Data;
using ChatConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatConnect.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;

    public AuthService(AppDbContext db) => _db = db;

    /// <summary>
    /// Finds an existing user by email or creates one automatically.
    /// </summary>
    public async Task<User> GetOrCreateUserAsync(string email)
    {
        email = email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null)
        {
            user = new User
            {
                Email = email,
                DisplayName = email.Split('@')[0],
                CreatedAt = DateTime.UtcNow,
                LastSeen = DateTime.UtcNow,
                IsOnline = false
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync();
        }
        return user;
    }

    public Task<User?> GetByIdAsync(int id) =>
        _db.Users.FirstOrDefaultAsync(u => u.Id == id);

    public async Task UpdateDisplayNameAsync(int userId, string displayName)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return;
        user.DisplayName = displayName.Trim();
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAvatarAsync(int userId, string url)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return;
        user.AvatarUrl = url;
        await _db.SaveChangesAsync();
    }

    public async Task<List<UserListItem>> GetOtherUsersAsync(int currentUserId)
    {
        return await _db.Users
            .Where(u => u.Id != currentUserId)
            .OrderBy(u => u.Email)
            .Select(u => new UserListItem
            {
                Id = u.Id,
                Email = u.Email,
                DisplayName = u.DisplayName,
                IsOnline = u.IsOnline,
                LastSeen = u.LastSeen,
                AvatarUrl = u.AvatarUrl
            })
            .ToListAsync();
    }

    public async Task SetPresenceAsync(int userId, bool isOnline)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return;
        user.IsOnline = isOnline;
        user.LastSeen = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }
}
