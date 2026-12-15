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
        var consumerGroupReady = false;

        _logger.LogInformation(
            "Redis consumer {ConsumerName} started for group {ConsumerGroup}",
            _consumerName,
            ConsumerGroup);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!consumerGroupReady)
                {
                    // Every API instance joins the same group. The first instance
                    // creates it; later instances accept BUSYGROUP as initialized.
                    try
                    {
                        await database.StreamCreateConsumerGroupAsync(
                            StreamKey,
                            ConsumerGroup,
                            "0-0",
                            createStream: true);
                    }
                    catch (RedisServerException ex) when (ex.Message.StartsWith("BUSYGROUP", StringComparison.Ordinal))
                    {
                        // Expected when another worker instance created the group first.
                    }

                    consumerGroupReady = true;
                    _logger.LogInformation(
                        "Redis consumer {ConsumerName} joined consumer group {ConsumerGroup}",
                        _consumerName,
                        ConsumerGroup);
                }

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
                if (ex is RedisServerException redisException &&
                    redisException.Message.StartsWith("NOGROUP", StringComparison.Ordinal))
                {
                    consumerGroupReady = false;
                }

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
            // Serialize ownership validation, retry accounting, DLQ insertion, and
            // acknowledgement. A worker whose claim was superseded cannot DLQ a
            // message another worker has already completed.
            const string failureScript = """
                local pending = redis.call('XPENDING', KEYS[1], ARGV[1], ARGV[3], ARGV[3], 1)
                if #pending == 0 or pending[1][2] ~= ARGV[2] then
                    return -1
                end

                local attempt = redis.call('HINCRBY', KEYS[2], ARGV[3], 1)
                if attempt < tonumber(ARGV[5]) then
                    return attempt
                end

                if redis.call('HEXISTS', KEYS[4], ARGV[3]) == 0 then
                    local fields = {}
                    for i = 6, #ARGV, 2 do
                        fields[#fields + 1] = ARGV[i]
                        fields[#fields + 1] = ARGV[i + 1]
                    end
                    fields[#fields + 1] = 'OriginalStreamEntryId'
                    fields[#fields + 1] = ARGV[3]
                    fields[#fields + 1] = 'FailureReason'
                    fields[#fields + 1] = ARGV[4]
                    fields[#fields + 1] = 'AttemptCount'
                    fields[#fields + 1] = tostring(attempt)
                    local deadLetterId = redis.call('XADD', KEYS[3], '*', unpack(fields))
                    redis.call('HSET', KEYS[4], ARGV[3], deadLetterId)
                end

                redis.call('XACK', KEYS[1], ARGV[1], ARGV[3])
                return attempt
                """;

            var scriptArguments = new RedisValue[5 + entry.Values.Length * 2];
            scriptArguments[0] = ConsumerGroup;
            scriptArguments[1] = _consumerName;
            scriptArguments[2] = entry.Id.ToString();
            scriptArguments[3] = failureReason;
            scriptArguments[4] = MaximumAttempts;
            for (var i = 0; i < entry.Values.Length; i++)
            {
                scriptArguments[5 + i * 2] = entry.Values[i].Name;
                scriptArguments[6 + i * 2] = entry.Values[i].Value;
            }

            var result = await database.ScriptEvaluateAsync(
                failureScript,
                new RedisKey[] { StreamKey, AttemptCountsKey, DeadLetterStreamKey, DeadLetterIndexKey },
                scriptArguments);
            attemptCount = (long)result;

            if (attemptCount < 0)
            {
                _logger.LogInformation(
                    "Ignoring failure from consumer {ConsumerName} for stream entry {EntryId}; it no longer owns the pending entry",
                    _consumerName,
                    entry.Id);
                return;
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failureHandlingException)
        {
            // If Redis cannot atomically record the failure, retain the PEL entry.
            _logger.LogError(
                failureHandlingException,
                "Could not record processing failure for stream entry {EntryId}; it remains pending",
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

        if (attemptCount >= MaximumAttempts)
        {
            _logger.LogError(
                exception,
                "Stream entry {EntryId} moved to the dead-letter stream after {AttemptCount} failed attempts",
                entry.Id,
                attemptCount);
        }
    }

}
