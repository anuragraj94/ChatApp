namespace ChatConnect.Models;

public class LoginViewModel
{
    public string Email { get; set; } = string.Empty;
}

public class UserListItem
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public DateTime LastSeen { get; set; }
    public int UnreadCount { get; set; }
    public string? LastMessagePreview { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public string? AvatarUrl { get; set; }
}

public class ChatViewModel
{
    public User CurrentUser { get; set; } = null!;
    public User OtherUser { get; set; } = null!;
    public List<Message> Messages { get; set; } = new();
}

public class CreateGroupViewModel
{
    public string Name { get; set; } = string.Empty;
    public List<UserListItem> AvailableUsers { get; set; } = new();
    public List<int> MemberIds { get; set; } = new();
}

public class GroupChatViewModel
{
    public int CurrentUserId { get; set; }
    public Group Group { get; set; } = null!;
    public List<User> Members { get; set; } = new();
    public List<Message> Messages { get; set; } = new();
    public bool IsAdmin { get; set; }
    public List<UserListItem> AvailableUsers { get; set; } = new();
}

public class ContactSummary
{
    public int UnreadCount { get; set; }
    public string? LastMessagePreview { get; set; }
    public DateTime? LastMessageAt { get; set; }
}

