using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PulseOps.Domain.Enums;
using PulseOps.Infrastructure.Redis;
using PulseOps.Application.DTOs;
using PulseOps.Application.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api")]
public class EventsController : ControllerBase
{
    private readonly EventService _eventService;
    private readonly RedisResponseCache _cache;
    private readonly ProjectService _projects;

    public EventsController(EventService eventService, RedisResponseCache cache, ProjectService projects)
    {
        _eventService = eventService;
        _cache = cache;
        _projects = projects;
    }

    [HttpPost("events")]
    [EnableRateLimiting("event-ingestion")]
    public async Task<IActionResult> CreateEvent(CreateEventRequest request)
    {
        var projectId = (Guid)HttpContext.Items["ProjectId"]!;
        try
        {
            var result = await _eventService.CreateAsync(
                projectId,
                request
            );

            return CreatedAtAction(
                nameof(GetEventById),
                new { id = result.Id },
                result
            );
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("projects/{projectId:guid}/events")]
    [Authorize]
    public async Task<IActionResult> GetProjectEvents(Guid projectId)
    {
        if (!await _projects.IsOwnedByAsync(projectId, CurrentUserId())) return NotFound();
        var key = $"pulseops:cache:events:project:{projectId}";
        var result = await _cache.GetAsync<List<EventResponse>>(key);
        if (result is null)
        {
            result = await _eventService.GetByProjectIdAsync(projectId);
            await _cache.SetAsync(key, result, TimeSpan.FromSeconds(5));
        }

        return Ok(result);
    }

    [HttpGet("events")]
    [Authorize]
    public async Task<IActionResult> GetEvents(
        [FromQuery] Guid? projectId,
        [FromQuery] EventStatus? status,
        [FromQuery] int limit = 100)
    {
        var ownerId = CurrentUserId();
        if (projectId.HasValue && !await _projects.IsOwnedByAsync(projectId.Value, ownerId)) return NotFound();
        if (!projectId.HasValue)
        {
            var ownProjects = await _projects.GetByOwnerAsync(ownerId);
            var ownEvents = new List<EventResponse>();
            foreach (var project in ownProjects) ownEvents.AddRange(await _eventService.GetByProjectIdAsync(project.Id));
            return Ok(ownEvents.Where(e => !status.HasValue || e.Status == status).OrderByDescending(e => e.ReceivedAtUtc).Take(limit));
        }
        if (limit is < 1 or > 500)
            return BadRequest(new { message = "Limit must be between 1 and 500." });

        var key = $"pulseops:cache:events:list:{projectId}:{status}:{limit}";
        var result = await _cache.GetAsync<List<EventResponse>>(key);
        if (result is null)
        {
            result = await _eventService.GetAsync(projectId, status, limit);
            await _cache.SetAsync(key, result, TimeSpan.FromSeconds(5));
        }
        return Ok(result);
    }

    [HttpGet("dashboard/summary")]
    [Authorize]
    public async Task<IActionResult> GetDashboardSummary()
    {
        var ownProjects = await _projects.GetByOwnerAsync(CurrentUserId());
        var ownEvents = new List<EventResponse>();
        foreach (var project in ownProjects) ownEvents.AddRange(await _eventService.GetByProjectIdAsync(project.Id));
        return Ok(new DashboardSummaryResponse(ownEvents.Count, ownEvents.Count(e => e.Status == EventStatus.Processed), ownEvents.Count(e => e.Status == EventStatus.Pending), ownEvents.Count(e => e.Status == EventStatus.Failed), ownEvents.Count == 0 ? 0 : Math.Round(ownEvents.Count(e => e.Status == EventStatus.Processed) * 100d / ownEvents.Count, 2), ownEvents.OrderByDescending(e => e.ReceivedAtUtc).Take(10).ToList()));
#pragma warning disable CS0162
        const string key = "pulseops:cache:dashboard:summary";
        var summary = await _cache.GetAsync<DashboardSummaryResponse>(key);
        if (summary is null)
        {
            summary = await _eventService.GetDashboardSummaryAsync();
            await _cache.SetAsync(key, summary, TimeSpan.FromSeconds(5));
        }
        return Ok(summary);
#pragma warning restore CS0162
    }

    [HttpGet("events/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> GetEventById(Guid id)
    {
        var eventRecord = await _eventService.GetByIdAsync(id);
        if (eventRecord is null || !await _projects.IsOwnedByAsync(eventRecord.ProjectId, CurrentUserId())) return NotFound();
        var key = $"pulseops:cache:events:{id}";
        var result = await _cache.GetAsync<EventResponse>(key);
        if (result is null)
        {
            result = await _eventService.GetByIdAsync(id);
            if (result is not null)
                await _cache.SetAsync(key, result, TimeSpan.FromSeconds(5));
        }

        if (result is null)
            return NotFound();

        return Ok(result);
    }

    private Guid CurrentUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
