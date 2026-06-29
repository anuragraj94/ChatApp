namespace ChatConnect.Models;

public class Message
{
    public int Id { get; set; }
    public int SenderId { get; set; }
    public int ReceiverId { get; set; }
    public int? GroupId { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
    public bool IsSystem { get; set; }

    // Delivery / read status
    public bool IsDelivered { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }

    // Edit / delete
    public bool IsEdited { get; set; }
    public DateTime? EditedAt { get; set; }
    public bool IsDeleted { get; set; }

    // Reply / quote
    public int? ReplyToId { get; set; }
    public string? ReplyPreview { get; set; }

    // Pin / forward
    public bool IsPinned { get; set; }
    public bool IsForwarded { get; set; }

    // text | file | image | contact | voice (see MessageTypes)
    public string MessageType { get; set; } = MessageTypes.Text;
    public string? AttachmentUrl { get; set; }
    public string? AttachmentName { get; set; }
}

public class MessageReaction
{
    public int Id { get; set; }
    public int MessageId { get; set; }
    public int UserId { get; set; }
    public string Emoji { get; set; } = string.Empty;
}

public class StarredMessage
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int MessageId { get; set; }
}

public class UserBlock
{
    public int Id { get; set; }
    public int BlockerId { get; set; }
    public int BlockedId { get; set; }
}
