using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PulseOps.Domain.Enums;
using PulseOps.Infrastructure.Redis;
using PulseOps.Application.DTOs;
using PulseOps.Application.Services;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api")]
public class EventsController : ControllerBase
{
    private readonly EventService _eventService;
    private readonly RedisResponseCache _cache;

    public EventsController(EventService eventService, RedisResponseCache cache)
    {
        _eventService = eventService;
        _cache = cache;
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
    public async Task<IActionResult> GetProjectEvents(Guid projectId)
    {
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
    public async Task<IActionResult> GetEvents(
        [FromQuery] Guid? projectId,
        [FromQuery] EventStatus? status,
        [FromQuery] int limit = 100)
    {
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
    public async Task<IActionResult> GetDashboardSummary()
    {
        const string key = "pulseops:cache:dashboard:summary";
        var summary = await _cache.GetAsync<DashboardSummaryResponse>(key);
        if (summary is null)
        {
            summary = await _eventService.GetDashboardSummaryAsync();
            await _cache.SetAsync(key, summary, TimeSpan.FromSeconds(5));
        }
        return Ok(summary);
    }

    [HttpGet("events/{id:guid}")]
    public async Task<IActionResult> GetEventById(Guid id)
    {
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
}
