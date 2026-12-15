using Microsoft.EntityFrameworkCore;
using PulseOps.Application.Interfaces;
using PulseOps.Application.DTOs;
using PulseOps.Domain.Entities;
using PulseOps.Domain.Enums;
using PulseOps.Infrastructure.Data;

namespace PulseOps.Infrastructure.Repositories;

public class PostgresEventRepository : IEventRepository
{
    private readonly AppDbContext _context;

    public PostgresEventRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Event eventItem)
    {
        await _context.Events.AddAsync(eventItem);
        await _context.SaveChangesAsync();
    }

    public async Task<Event?> GetByIdAsync(Guid id)
    {
        return await _context.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task<List<Event>> GetByProjectIdAsync(Guid projectId)
    {
        return await _context.Events
            .AsNoTracking()
            .Where(e => e.ProjectId == projectId)
            .OrderByDescending(e => e.ReceivedAtUtc)
            .ToListAsync();
    }

    public async Task<List<Event>> GetAsync(Guid? projectId, EventStatus? status, int limit)
    {
        var query = _context.Events.AsNoTracking().AsQueryable();

        if (projectId.HasValue)
            query = query.Where(e => e.ProjectId == projectId.Value);

        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);

        return await query
            .OrderByDescending(e => e.ReceivedAtUtc)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<DashboardSummaryResponse> GetDashboardSummaryAsync()
    {
        var events = _context.Events.AsNoTracking();
        var total = await events.LongCountAsync();
        var processed = await events.LongCountAsync(e => e.Status == EventStatus.Processed);
        var pending = await events.LongCountAsync(e => e.Status == EventStatus.Pending);
        var failed = await events.LongCountAsync(e => e.Status == EventStatus.Failed);
        var recent = await events
            .OrderByDescending(e => e.ReceivedAtUtc)
            .Take(10)
            .ToListAsync();

        return new DashboardSummaryResponse(
            total,
            processed,
            pending,
            failed,
            total == 0 ? 0 : Math.Round(processed * 100d / total, 2),
            recent.Select(e => new EventResponse(
                e.Id,
                e.ProjectId,
                e.EventType,
                e.Payload,
                e.Status,
                e.ReceivedAtUtc,
                e.ProcessedAtUtc)).ToList());
    }
    public async Task MarkAsProcessedAsync(Guid id)
    {
        var updatedRows = await _context.Events
            .Where(e => e.Id == id && e.Status != EventStatus.Processed)
            .ExecuteUpdateAsync(update => update
                .SetProperty(e => e.Status, EventStatus.Processed)
                .SetProperty(e => e.ProcessedAtUtc, DateTime.UtcNow));

        if (updatedRows > 0)
            return;

        // An already-processed event is a successful duplicate delivery. Check
        // existence separately so the established missing-event failure remains.
        var eventExists = await _context.Events
            .AnyAsync(e => e.Id == id);

        if (!eventExists)
            throw new KeyNotFoundException("Event not found.");
    }
}
