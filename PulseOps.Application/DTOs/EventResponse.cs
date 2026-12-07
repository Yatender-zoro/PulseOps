using PulseOps.Domain.Enums;

namespace PulseOps.Application.DTOs;

public record EventResponse(
    Guid Id,
    Guid ProjectId,
    string EventType,
    string Payload,
    EventStatus Status,
    DateTime ReceivedAtUtc,
    DateTime? ProcessedAtUtc
);