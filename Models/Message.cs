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

    // text | file | image | contact
    public string MessageType { get; set; } = "text";
    public string? AttachmentUrl { get; set; }
    public string? AttachmentName { get; set; }
}
