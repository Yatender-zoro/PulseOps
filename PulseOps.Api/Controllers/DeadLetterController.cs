using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using PulseOps.Infrastructure.Redis;
using StackExchange.Redis;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api/dead-letter")]
public sealed class DeadLetterController : ControllerBase
{
    private const string DeadLetterStream = "pulseops:events:dead-letter";
    private const string ReplayStream = "pulseops:events";
    private const string ReplayIndex = "pulseops:events:dead-letter:replay-index";
    private readonly IDatabase _database;

    public DeadLetterController(RedisConnection redisConnection)
    {
        _database = redisConnection.Database;
    }

    [HttpGet]
    public async Task<IActionResult> GetDeadLetters([FromQuery] int limit = 100)
    {
        if (limit is < 1 or > 500)
            return BadRequest(new { message = "Limit must be between 1 and 500." });

        var entries = await _database.StreamRangeAsync(
            DeadLetterStream,
            minId: "-",
            maxId: "+",
            count: limit,
            messageOrder: Order.Descending);

        return Ok(entries.Select(entry => new
        {
            id = entry.Id.ToString(),
            fields = entry.Values.ToDictionary(field => field.Name.ToString(), field => field.Value.ToString())
        }));
    }

    [HttpPost("{entryId}/replay")]
    public async Task<IActionResult> Replay(string entryId)
    {
        var idParts = entryId.Split('-');
        if (idParts.Length != 2 ||
            !ulong.TryParse(idParts[0], NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
            !ulong.TryParse(idParts[1], NumberStyles.None, CultureInfo.InvariantCulture, out _))
        {
            return BadRequest(new { message = "Invalid Redis stream entry ID." });
        }

        var entries = await _database.StreamRangeAsync(
            DeadLetterStream,
            minId: entryId,
            maxId: entryId,
            count: 1);

        if (entries.Length == 0)
            return NotFound(new { message = "Dead-letter entry not found." });

        var fields = entries[0].Values.ToDictionary(
            field => field.Name.ToString(),
            field => field.Value);

        if (!fields.TryGetValue("EventId", out var eventId) ||
            !fields.TryGetValue("ProjectId", out var projectId) ||
            !fields.TryGetValue("EventType", out var eventType) ||
            !fields.TryGetValue("Payload", out var payload))
        {
            return BadRequest(new { message = "Dead-letter entry is missing required event fields." });
        }

        const string replayScript = """
            local existing = redis.call('HGET', KEYS[2], ARGV[1])
            if existing then
                return existing
            end
            local replayId = redis.call('XADD', KEYS[1], '*',
                'EventId', ARGV[2],
                'ProjectId', ARGV[3],
                'EventType', ARGV[4],
                'Payload', ARGV[5],
                'ReplayedFromDlqId', ARGV[1])
            redis.call('HSET', KEYS[2], ARGV[1], replayId)
            return replayId
            """;

        var replayId = (RedisValue)await _database.ScriptEvaluateAsync(
            replayScript,
            new RedisKey[] { ReplayStream, ReplayIndex },
            new RedisValue[] { entryId, eventId, projectId, eventType, payload });

        return Ok(new { deadLetterEntryId = entryId, replayStreamEntryId = replayId.ToString() });
    }
}
