using PulseOps.Application.DTOs;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using PulseOps.Application.Security;

namespace PulseOps.Application.Services;

public class ProjectService
{
    private readonly IProjectRepository _repository;

    public ProjectService(IProjectRepository repository)
    {
        _repository = repository;
    }

    public async Task<CreateProjectResponse> CreateAsync(
        CreateProjectRequest request, Guid? ownerUserId = null)
    {
        var apiKey = ApiKeyGenerator.Generate();
        var apiKeyHash = ApiKeyGenerator.Hash(apiKey);
        var project = Project.CreateForOwner(
            request.Name,
            request.Description,
            apiKeyHash,
            ownerUserId
        );

        await _repository.AddAsync(project);

        return new CreateProjectResponse(
            project.Id,
            project.Name,
            project.Description,
            project.CreatedAtUtc,
            apiKey
        );
    }

    public async Task<List<ProjectResponse>> GetByOwnerAsync(Guid ownerId) =>
        (await _repository.GetByOwnerAsync(ownerId)).Select(MapToResponse).ToList();

    public Task<bool> IsOwnedByAsync(Guid projectId, Guid ownerId) => _repository.IsOwnedByAsync(projectId, ownerId);

    public async Task<List<ProjectResponse>> GetAllAsync()
    {
        var projects = await _repository.GetAllAsync();

        return projects.Select(MapToResponse).ToList();
    }

    public async Task<ProjectResponse?> GetByIdAsync(Guid id)
    {
        var project = await _repository.GetByIdAsync(id);

        return project is null ? null : MapToResponse(project);
    }

    public async Task<string?> RotateApiKeyAsync(Guid id)
    {
        var project = await _repository.GetByIdAsync(id);
        if (project is null)
            return null;

        var apiKey = ApiKeyGenerator.Generate();
        project.RotateApiKeyHash(ApiKeyGenerator.Hash(apiKey));
        await _repository.UpdateApiKeyHashAsync(project);
        return apiKey;
    }

    public async Task<bool> UpdateAsync(Guid id, string name, string description)
    {
        var project = await _repository.GetByIdAsync(id);
        if (project is null) return false;
        project.UpdateDetails(name, description);
        await _repository.UpdateApiKeyHashAsync(project);
        return true;
    }

    public async Task<bool> RevokeApiKeyAsync(Guid id)
    {
        var project = await _repository.GetByIdAsync(id);
        if (project is null) return false;
        project.RotateApiKeyHash(PulseOps.Application.Security.ApiKeyGenerator.Hash(Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")));
        await _repository.UpdateApiKeyHashAsync(project);
        return true;
    }

    private static ProjectResponse MapToResponse(Project project)
    {
        return new ProjectResponse(
            project.Id,
            project.Name,
            project.Description,
            project.CreatedAtUtc
        );
    }
}
