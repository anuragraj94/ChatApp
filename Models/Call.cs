namespace ChatConnect.Models;

public enum CallStatus
{
    Ringing,
    Accepted,
    Rejected,
    Ended,
    Missed
}

public class Call
{
    public int Id { get; set; }
    public int CallerId { get; set; }
    public int ReceiverId { get; set; }
    public CallStatus Status { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
}
