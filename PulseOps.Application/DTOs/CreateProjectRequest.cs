namespace PulseOps.Application.DTOs;

public record CreateProjectRequest(
    string Name,
    string Description
);