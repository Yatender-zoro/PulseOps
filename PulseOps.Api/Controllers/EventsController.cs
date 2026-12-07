using Microsoft.AspNetCore.Mvc;
using PulseOps.Application.DTOs;
using PulseOps.Application.Services;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api")]
public class EventsController : ControllerBase
{
    private readonly EventService _eventService;

    public EventsController(EventService eventService)
    {
        _eventService = eventService;
    }

    [HttpPost("events")]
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
        var result = await _eventService.GetByProjectIdAsync(projectId);

        return Ok(result);
    }

    [HttpGet("events/{id:guid}")]
    public async Task<IActionResult> GetEventById(Guid id)
    {
        var result = await _eventService.GetByIdAsync(id);

        if (result is null)
            return NotFound();

        return Ok(result);
    }
}