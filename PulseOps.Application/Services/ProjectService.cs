using PulseOps.Application.DTOs;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;

namespace PulseOps.Application.Services;

public class ProjectService
{
    private readonly IProjectRepository _repository;

    public ProjectService(IProjectRepository repository)
    {
        _repository = repository;
    }

    public async Task<ProjectResponse> CreateAsync(
        CreateProjectRequest request)
    {
        var project = Project.Create(
            request.Name,
            request.Description
        );

        await _repository.AddAsync(project);

        return MapToResponse(project);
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