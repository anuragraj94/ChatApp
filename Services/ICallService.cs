using ChatConnect.Models;

namespace ChatConnect.Services;

public interface ICallService
{
    Task<Call> StartCallAsync(int callerId, int receiverId);
    Task UpdateStatusAsync(int callId, CallStatus status);
}
