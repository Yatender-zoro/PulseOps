using PulseOps.Domain.Entities;
using PulseOps.Domain.Enums;
using PulseOps.Application.DTOs;

namespace PulseOps.Application.Interfaces;

public interface IEventRepository
{
    Task AddAsync(Event eventItem);

    Task<Event?> GetByIdAsync(Guid id);

    Task<List<Event>> GetByProjectIdAsync(Guid projectId);
    Task<List<Event>> GetAsync(Guid? projectId, EventStatus? status, int limit);
    Task<DashboardSummaryResponse> GetDashboardSummaryAsync();
    Task MarkAsProcessedAsync(Guid id);
}
