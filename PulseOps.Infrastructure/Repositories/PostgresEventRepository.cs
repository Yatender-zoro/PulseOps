using Microsoft.EntityFrameworkCore;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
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
    public async Task MarkAsProcessedAsync(Guid id)
    {
        var eventItem = await _context.Events
            .FirstOrDefaultAsync(e => e.Id == id);

        if (eventItem == null)
            throw new KeyNotFoundException("Event not found.");

        eventItem.MarkAsProcessed();

        await _context.SaveChangesAsync();
    }
}