using Microsoft.AspNetCore.SignalR;

namespace ChatConnect.Infrastructure;

/// <summary>
/// Logs and converts unexpected hub exceptions into a generic HubException
/// so internal details are never leaked to clients.
/// </summary>
public sealed class HubExceptionFilter : IHubFilter
{
    private readonly ILogger<HubExceptionFilter> _logger;

    public HubExceptionFilter(ILogger<HubExceptionFilter> logger) => _logger = logger;

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext context,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        try
        {
            return await next(context);
        }
        catch (HubException)
        {
            throw; // already client-safe
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error invoking hub method {Method}", context.HubMethodName);
            throw new HubException("A server error occurred while processing your request.");
        }
    }
}
