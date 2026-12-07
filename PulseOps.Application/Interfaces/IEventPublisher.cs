
using PulseOps.Domain.Entities;

namespace PulseOps.Application.Interfaces;

public interface IEventPublisher
{
    Task PublishAsync(Event eventItem);
}
