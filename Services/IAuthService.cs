using ChatConnect.Models;

namespace ChatConnect.Services;

public interface IAuthService
{
    Task<User> GetOrCreateUserAsync(string email);
    Task<User?> GetByIdAsync(int id);
    Task UpdateDisplayNameAsync(int userId, string displayName);
    Task UpdateAvatarAsync(int userId, string url);
    Task<List<UserListItem>> GetOtherUsersAsync(int currentUserId);
    Task SetPresenceAsync(int userId, bool isOnline);
}
