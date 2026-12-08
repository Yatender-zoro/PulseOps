using PulseOps.Domain.Enums;

namespace PulseOps.Domain.Entities;

public class Event
{
    public Guid Id { get; private set; }

    public Guid ProjectId { get; private set; }

    public string EventType { get; private set; } = string.Empty;

    public string Payload { get; private set; } = string.Empty;

    public EventStatus Status { get; private set; }

    public DateTime ReceivedAtUtc { get; private set; }

    public DateTime? ProcessedAtUtc { get; private set; }

    private Event()
    {
    }

    private Event(Guid projectId, string eventType, string payload)
    {
        Id = Guid.NewGuid();
        ProjectId = projectId;
        EventType = eventType;
        Payload = payload;
        Status = EventStatus.Pending;
        ReceivedAtUtc = DateTime.UtcNow;
    }

    public static Event Create(
        Guid projectId,
        string eventType,
        string payload)
    {
        if (projectId == Guid.Empty)
            throw new ArgumentException("Project ID is required.");

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.");

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Event payload is required.");

        return new Event(projectId, eventType.Trim(), payload);
    }
    public void MarkAsProcessed()
    {
        Status = EventStatus.Processed;
        ProcessedAtUtc = DateTime.UtcNow;
    }
}