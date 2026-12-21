using Microsoft.AspNetCore.Mvc;
using PulseOps.Application.Services;
using PulseOps.Application.DTOs;
using PulseOps.Infrastructure.Redis;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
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
        var project = await _service.CreateAsync(request, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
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
        var ownerId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return Ok(await _service.GetByOwnerAsync(ownerId));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        if (!await _service.IsOwnedByAsync(id, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))) return NotFound();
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
        if (!await _service.IsOwnedByAsync(id, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))) return NotFound();
        var apiKey = await _service.RotateApiKeyAsync(id);
        if (apiKey is null)
            return NotFound();

        return Ok(new { projectId = id, apiKey, rotatedAtUtc = DateTime.UtcNow });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, CreateProjectRequest request)
    {
        var owner = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!await _service.IsOwnedByAsync(id, owner)) return NotFound();
        try { return await _service.UpdateAsync(id, request.Name, request.Description) ? NoContent() : NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("{id:guid}/api-key")]
    public async Task<IActionResult> RevokeApiKey(Guid id)
    {
        if (!await _service.IsOwnedByAsync(id, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))) return NotFound();
        return await _service.RevokeApiKeyAsync(id) ? NoContent() : NotFound();
    }
}
