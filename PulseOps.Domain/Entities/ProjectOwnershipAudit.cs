namespace PulseOps.Domain.Entities;
public sealed class ProjectOwnershipAudit
{
    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime AssignedAtUtc { get; private set; }
    public string Actor { get; private set; } = string.Empty;
    private ProjectOwnershipAudit() { }
    public ProjectOwnershipAudit(Guid projectId, Guid userId, string actor)
    { Id = Guid.NewGuid(); ProjectId = projectId; UserId = userId; Actor = actor; AssignedAtUtc = DateTime.UtcNow; }
}
