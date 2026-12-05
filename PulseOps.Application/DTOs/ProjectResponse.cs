namespace PulseOps.Application.DTOs;

public record ProjectResponse(
    Guid Id,
    string Name,
    string Description,
    DateTime CreatedAtUtc
);