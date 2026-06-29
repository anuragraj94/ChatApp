using System.Collections.Concurrent;

namespace ChatConnect.Services;

/// <summary>
/// Tracks active SignalR connections per user (supports multiple tabs).
/// </summary>
public class ConnectionManager : IConnectionManager
{
    private readonly ConcurrentDictionary<int, HashSet<string>> _connections = new();

    public bool Add(int userId, string connectionId)
    {
        var set = _connections.GetOrAdd(userId, _ => new HashSet<string>());
        lock (set)
        {
            bool firstConnection = set.Count == 0;
            set.Add(connectionId);
            return firstConnection;
        }
    }

    public bool Remove(int userId, string connectionId)
    {
        if (!_connections.TryGetValue(userId, out var set)) return false;
        lock (set)
        {
            set.Remove(connectionId);
            if (set.Count == 0)
            {
                _connections.TryRemove(userId, out _);
                return true; // user fully offline
            }
        }
        return false;
    }

    public IReadOnlyCollection<string> GetConnections(int userId) =>
        _connections.TryGetValue(userId, out var set)
            ? set.ToList()
            : Array.Empty<string>();

    public bool IsOnline(int userId) => _connections.ContainsKey(userId);
}
