using PulseOps.Domain.Entities;

namespace PulseOps.Application.Interfaces;

public interface IProjectRepository
{
    Task AddAsync(Project project);

    Task<List<Project>> GetAllAsync();

    Task<Project?> GetByIdAsync(Guid id);
    Task<Project?> GetByApiKeyHashAsync(string apiKeyHash);
    Task UpdateApiKeyHashAsync(Project project);
}
