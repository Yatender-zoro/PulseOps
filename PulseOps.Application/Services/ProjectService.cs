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
        CreateProjectRequest request)
    {
        var apiKey = ApiKeyGenerator.Generate();
        var apiKeyHash = ApiKeyGenerator.Hash(apiKey);
        var project = Project.Create(
            request.Name,
            request.Description,
            apiKeyHash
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
