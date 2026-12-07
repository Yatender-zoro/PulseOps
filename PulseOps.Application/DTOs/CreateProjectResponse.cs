namespace PulseOps.Application.DTOs;

public record CreateProjectResponse(
    Guid Id,
    string Name,
    string Description,
    DateTime CreatedAtUtc,
    string ApiKey
);