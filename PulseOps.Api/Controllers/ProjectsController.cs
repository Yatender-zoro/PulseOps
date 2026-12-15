using Microsoft.AspNetCore.Mvc;
using PulseOps.Application.Services;
using PulseOps.Application.DTOs;
using PulseOps.Infrastructure.Redis;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProjectsController : ControllerBase
{
    private readonly ProjectService _service;
    private readonly RedisResponseCache _cache;

    public ProjectsController(ProjectService service, RedisResponseCache cache)
    {
        _service = service;
        _cache = cache;
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateProjectRequest request)
    {
        var project = await _service.CreateAsync(request);
        await _cache.RemoveAsync("pulseops:cache:projects:list");

        return CreatedAtAction(
            nameof(GetById),
            new { id = project.Id },
            project
        );
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        const string key = "pulseops:cache:projects:list";
        var projects = await _cache.GetAsync<List<ProjectResponse>>(key);
        if (projects is null)
        {
            projects = await _service.GetAllAsync();
            await _cache.SetAsync(key, projects, TimeSpan.FromSeconds(30));
        }

        return Ok(projects);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var key = $"pulseops:cache:projects:{id}";
        var project = await _cache.GetAsync<ProjectResponse>(key);
        if (project is null)
        {
            project = await _service.GetByIdAsync(id);
            if (project is not null)
                await _cache.SetAsync(key, project, TimeSpan.FromSeconds(30));
        }

        if (project is null)
            return NotFound();

        return Ok(project);
    }

    [HttpPost("{id:guid}/api-key/rotate")]
    public async Task<IActionResult> RotateApiKey(Guid id)
    {
        var apiKey = await _service.RotateApiKeyAsync(id);
        if (apiKey is null)
            return NotFound();

        return Ok(new { projectId = id, apiKey, rotatedAtUtc = DateTime.UtcNow });
    }
}
