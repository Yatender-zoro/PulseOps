
using StackExchange.Redis;

namespace PulseOps.Infrastructure.Redis;

public sealed class RedisConnection : IDisposable
{
    private readonly ConnectionMultiplexer _connection;

    public RedisConnection(string connectionString)
    {
        _connection = ConnectionMultiplexer.Connect(connectionString);
    }

    public IDatabase Database => _connection.GetDatabase();

    public void Dispose() => _connection.Dispose();
}
