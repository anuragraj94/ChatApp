using ChatConnect.Data;
using ChatConnect.Models;
using Microsoft.EntityFrameworkCore;

namespace ChatConnect.Services;

public class CallService : ICallService
{
    private readonly AppDbContext _db;

    public CallService(AppDbContext db) => _db = db;

    public async Task<Call> StartCallAsync(int callerId, int receiverId)
    {
        var call = new Call
        {
            CallerId = callerId,
            ReceiverId = receiverId,
            Status = CallStatus.Ringing,
            StartedAt = DateTime.UtcNow
        };
        _db.Calls.Add(call);
        await _db.SaveChangesAsync();
        return call;
    }

    public async Task UpdateStatusAsync(int callId, CallStatus status)
    {
        var call = await _db.Calls.FirstOrDefaultAsync(c => c.Id == callId);
        if (call == null) return;
        call.Status = status;
        if (status is CallStatus.Ended or CallStatus.Rejected or CallStatus.Missed)
            call.EndedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }
}
