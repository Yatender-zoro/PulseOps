namespace PulseOps.Application.DTOs;

public record CreateEventRequest(
    string EventType,
    string Payload
);