using System.Collections.Concurrent;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;

namespace PulseOps.Infrastructure.Repositories;

public class InMemoryProjectRepository : IProjectRepository
{
    private readonly ConcurrentDictionary<Guid, Project> _projects = new();

    public Task AddAsync(Project project)
    {
        _projects.TryAdd(project.Id, project);

        return Task.CompletedTask;
    }

    public Task<List<Project>> GetAllAsync()
    {
        return Task.FromResult(_projects.Values.ToList());
    }

    public Task<Project?> GetByIdAsync(Guid id)
    {
        _projects.TryGetValue(id, out var project);

        return Task.FromResult(project);
    }
    public Task<Project?> GetByApiKeyHashAsync(string apiKeyHash)
    {
        var project = _projects.Values
            .FirstOrDefault(p => p.ApiKeyHash == apiKeyHash);

        return Task.FromResult(project);
    }

    public Task UpdateApiKeyHashAsync(Project project)
    {
        _projects[project.Id] = project;
        return Task.CompletedTask;
    }
}
