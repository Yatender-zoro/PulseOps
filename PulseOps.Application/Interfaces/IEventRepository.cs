using PulseOps.Domain.Entities;

namespace PulseOps.Application.Interfaces;

public interface IEventRepository
{
    Task AddAsync(Event eventItem);

    Task<Event?> GetByIdAsync(Guid id);

    Task<List<Event>> GetByProjectIdAsync(Guid projectId);
    Task MarkAsProcessedAsync(Guid id);
}