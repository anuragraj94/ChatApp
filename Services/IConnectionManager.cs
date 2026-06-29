namespace ChatConnect.Services;

public interface IConnectionManager
{
    bool Add(int userId, string connectionId);
    bool Remove(int userId, string connectionId);
    IReadOnlyCollection<string> GetConnections(int userId);
    bool IsOnline(int userId);
}
