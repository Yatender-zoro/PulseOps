using PulseOps.Domain.Entities;

namespace PulseOps.Application.Interfaces;

public interface IProjectRepository
{
    Task AddAsync(Project project);

    Task<List<Project>> GetAllAsync();

    Task<Project?> GetByIdAsync(Guid id);
    Task<Project?> GetByApiKeyHashAsync(string apiKeyHash);
    Task UpdateApiKeyHashAsync(Project project);
    Task<List<Project>> GetByOwnerAsync(Guid ownerId);
    Task<bool> IsOwnedByAsync(Guid projectId, Guid ownerId);
    Task<bool> AssignOwnerAsync(Guid projectId, Guid ownerId);
    Task<bool> AssignOwnerWithAuditAsync(Guid projectId, Guid ownerId, string actor);
}
