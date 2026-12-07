
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using StackExchange.Redis;

namespace PulseOps.Infrastructure.Redis;

public class RedisEventPublisher : IEventPublisher
{
    private readonly IDatabase _database;

    public RedisEventPublisher(RedisConnection redisConnection)
    {
        _database = redisConnection.Database;
    }

    public async Task PublishAsync(Event eventItem)
    {
        await _database.StreamAddAsync(
            "pulseops:events",
            new NameValueEntry[]
            {
                new("EventId", eventItem.Id.ToString()),
                new("ProjectId", eventItem.ProjectId.ToString()),
                new("EventType", eventItem.EventType),
                new("Payload", eventItem.Payload)
            }
        );
    }
}
