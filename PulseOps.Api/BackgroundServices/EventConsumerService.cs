using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PulseOps.Application.Interfaces;
using PulseOps.Infrastructure.Redis;
using StackExchange.Redis;

namespace PulseOps.API.BackgroundServices;

public class EventConsumerService : BackgroundService
{
    private const string StreamKey = "pulseops:events";
    private const string DeadLetterStreamKey = "pulseops:events:dead-letter";
    private const string AttemptCountsKey = "pulseops:events:attempt-counts";
    private const string DeadLetterIndexKey = "pulseops:events:dead-letter:index";
    private const string ConsumerGroup = "pulseops-workers";
    private const int BatchSize = 10;
    private const int MaximumAttempts = 3;
    private static readonly TimeSpan ClaimIdleTime = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan PollDelay = TimeSpan.FromSeconds(1);

    private readonly RedisConnection _redisConnection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EventConsumerService> _logger;
    private readonly string _consumerName = $"{Environment.MachineName}-{Guid.NewGuid():N}";

    public EventConsumerService(
        RedisConnection redisConnection,
        IServiceScopeFactory scopeFactory,
        ILogger<EventConsumerService> logger)
    {
        _redisConnection = redisConnection;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var database = _redisConnection.Database;
        var claimCursor = "0-0";

        _logger.LogInformation(
            "Redis consumer {ConsumerName} started for group {ConsumerGroup}",
            _consumerName,
            ConsumerGroup);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var claimedMessages = await database.StreamAutoClaimAsync(
                    StreamKey,
                    ConsumerGroup,
                    _consumerName,
                    (long)ClaimIdleTime.TotalMilliseconds,
                    claimCursor,
                    BatchSize);

                claimCursor = claimedMessages.NextStartId;

                foreach (var entry in claimedMessages.ClaimedEntries)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    await ProcessEventAsync(entry, database, stoppingToken);
                }

                var newMessages = await database.StreamReadGroupAsync(
                    StreamKey,
                    ConsumerGroup,
                    _consumerName,
                    StreamPosition.NewMessages,
                    count: BatchSize);

                foreach (var entry in newMessages)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    await ProcessEventAsync(entry, database, stoppingToken);
                }

                await Task.Delay(PollDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Redis consumer {ConsumerName} encountered an error", _consumerName);

                try
                {
                    await Task.Delay(PollDelay, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        _logger.LogInformation("Redis consumer {ConsumerName} stopped", _consumerName);
    }

    private async Task ProcessEventAsync(
        StreamEntry entry,
        IDatabase database,
        CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();

        Guid eventId;
        var eventIdField = entry.Values.FirstOrDefault(x => x.Name == "EventId");
        if (eventIdField == default ||
            !Guid.TryParse(eventIdField.Value.ToString(), out eventId) ||
            eventId == Guid.Empty)
        {
            await HandleProcessingFailureAsync(
                entry,
                "Stream entry has a missing or invalid EventId.",
                database,
                stoppingToken);
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var eventRepository = scope.ServiceProvider.GetRequiredService<IEventRepository>();
            await eventRepository.MarkAsProcessedAsync(eventId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await HandleProcessingFailureAsync(
                entry,
                ex.Message,
                database,
                stoppingToken,
                ex);
            return;
        }

        // PostgreSQL has committed successfully. Redis ACK failures are delivery
        // bookkeeping failures, not processing failures, so they must not consume
        // the retry budget or move a successfully processed event to the DLQ.
        stoppingToken.ThrowIfCancellationRequested();
        try
        {
            await database.StreamAcknowledgeAsync(StreamKey, ConsumerGroup, entry.Id);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception acknowledgementException)
        {
            _logger.LogError(
                acknowledgementException,
                "PostgreSQL processing succeeded for event {EventId}, but Redis acknowledgement failed for stream entry {EntryId}; it remains pending",
                eventId,
                entry.Id);
            return;
        }

        try
        {
            await database.HashDeleteAsync(AttemptCountsKey, entry.Id.ToString());
        }
        catch (Exception cleanupException)
        {
            _logger.LogWarning(
                cleanupException,
                "Could not remove retry metadata for successfully processed stream entry {EntryId}",
                entry.Id);
        }

        _logger.LogInformation("Event {EventId} processed from stream entry {EntryId}", eventId, entry.Id);
    }

    private async Task HandleProcessingFailureAsync(
        StreamEntry entry,
        string failureReason,
        IDatabase database,
        CancellationToken stoppingToken,
        Exception? exception = null)
    {
        long attemptCount;
        try
        {
            attemptCount = await database.HashIncrementAsync(AttemptCountsKey, entry.Id.ToString());
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception attemptException)
        {
            // Without a durable count, leave the message pending so recovery can retry.
            _logger.LogError(
                attemptException,
                "Could not record processing attempt for stream entry {EntryId}; it remains pending",
                entry.Id);
            return;
        }

        _logger.LogError(
            exception,
            "Processing attempt {AttemptCount}/{MaximumAttempts} failed for stream entry {EntryId}: {FailureReason}",
            attemptCount,
            MaximumAttempts,
            entry.Id,
            failureReason);

        if (attemptCount < MaximumAttempts)
        {
            return;
        }

        try
        {
            var deadLetterFields = entry.Values
                .Append(new NameValueEntry("OriginalStreamEntryId", entry.Id))
                .Append(new NameValueEntry("FailureReason", failureReason))
                .Append(new NameValueEntry("AttemptCount", attemptCount))
                .ToArray();

            // Atomically check the original-ID index, append to the DLQ, and record
            // the index. Repeated processing cannot append a second DLQ copy.
            const string deadLetterScript = """
                if redis.call('HEXISTS', KEYS[2], ARGV[1]) == 1 then
                    return 0
                end
                local fields = {}
                for i = 2, #ARGV do
                    fields[#fields + 1] = ARGV[i]
                end
                local deadLetterId = redis.call('XADD', KEYS[1], '*', unpack(fields))
                redis.call('HSET', KEYS[2], ARGV[1], deadLetterId)
                return 1
                """;

            var scriptArguments = new RedisValue[1 + deadLetterFields.Length * 2];
            scriptArguments[0] = entry.Id.ToString();
            for (var i = 0; i < deadLetterFields.Length; i++)
            {
                scriptArguments[1 + i * 2] = deadLetterFields[i].Name;
                scriptArguments[2 + i * 2] = deadLetterFields[i].Value;
            }

            await database.ScriptEvaluateAsync(
                deadLetterScript,
                new RedisKey[] { DeadLetterStreamKey, DeadLetterIndexKey },
                scriptArguments);

            await database.StreamAcknowledgeAsync(StreamKey, ConsumerGroup, entry.Id);

            _logger.LogError(
                exception,
                "Stream entry {EntryId} moved to the dead-letter stream after {AttemptCount} failed attempts",
                entry.Id,
                attemptCount);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception deadLetterException)
        {
            // Preserve the PEL entry if writing the DLQ or acknowledging fails.
            // A retry can safely repeat the DLQ write with the same entry ID.
            _logger.LogError(
                deadLetterException,
                "Could not move stream entry {EntryId} to the dead-letter stream; original remains pending",
                entry.Id);
        }
    }

}
