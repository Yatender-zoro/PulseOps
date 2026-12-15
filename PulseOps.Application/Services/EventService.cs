using System.Text.Json;
using PulseOps.Application.DTOs;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using PulseOps.Domain.Enums;

namespace PulseOps.Application.Services;

public class EventService
{
    private readonly IEventRepository _eventRepository;
    private readonly IEventPublisher _eventPublisher;

    public EventService(IEventRepository eventRepository,IEventPublisher eventPublisher)
    {
        _eventRepository = eventRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<EventResponse> CreateAsync(
        Guid projectId,
        CreateEventRequest request)
    {
        try
        {
            using var document = JsonDocument.Parse(request.Payload);
        }
        catch (JsonException)
        {
            throw new ArgumentException("Invalid JSON payload.");
        }

        var eventItem = Event.Create(
            projectId,
            request.EventType,
            request.Payload
        );

        await _eventRepository.AddAsync(eventItem);
        await _eventPublisher.PublishAsync(eventItem);

        return MapToResponse(eventItem);
    }

    public async Task<EventResponse?> GetByIdAsync(Guid id)
    {
        var eventItem = await _eventRepository.GetByIdAsync(id);

        return eventItem is null ? null : MapToResponse(eventItem);
    }

    public async Task<List<EventResponse>> GetByProjectIdAsync(Guid projectId)
    {
        var events = await _eventRepository.GetByProjectIdAsync(projectId);

        return events.Select(MapToResponse).ToList();
    }

    public async Task<List<EventResponse>> GetAsync(Guid? projectId, EventStatus? status, int limit)
    {
        var events = await _eventRepository.GetAsync(projectId, status, limit);
        return events.Select(MapToResponse).ToList();
    }

    public Task<DashboardSummaryResponse> GetDashboardSummaryAsync() =>
        _eventRepository.GetDashboardSummaryAsync();

    private static EventResponse MapToResponse(Event eventItem)
    {
        return new EventResponse(
            eventItem.Id,
            eventItem.ProjectId,
            eventItem.EventType,
            eventItem.Payload,
            eventItem.Status,
            eventItem.ReceivedAtUtc,
            eventItem.ProcessedAtUtc
        );
    }
}
