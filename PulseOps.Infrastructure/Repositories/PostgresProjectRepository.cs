
using Microsoft.EntityFrameworkCore;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using PulseOps.Infrastructure.Data;

namespace PulseOps.Infrastructure.Repositories;

public class PostgresProjectRepository : IProjectRepository
{
    private readonly AppDbContext _context;

    public PostgresProjectRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Project project)
    {
        await _context.Projects.AddAsync(project);
        await _context.SaveChangesAsync();
    }

    public async Task<List<Project>> GetAllAsync()
    {
        return await _context.Projects.ToListAsync();
    }

    public Task<List<Project>> GetByOwnerAsync(Guid ownerId) => _context.Projects.AsNoTracking().Where(p => p.OwnerUserId == ownerId).ToListAsync();

    public Task<bool> IsOwnedByAsync(Guid projectId, Guid ownerId) => _context.Projects.AnyAsync(p => p.Id == projectId && p.OwnerUserId == ownerId);

    public async Task<bool> AssignOwnerAsync(Guid projectId, Guid ownerId)
    {
        var count = await _context.Projects.Where(p => p.Id == projectId && p.OwnerUserId == null).ExecuteUpdateAsync(u => u.SetProperty(p => p.OwnerUserId, ownerId));
        return count == 1;
    }

    public async Task<bool> AssignOwnerWithAuditAsync(Guid projectId, Guid ownerId, string actor)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var count = await _context.Projects.Where(p => p.Id == projectId && p.OwnerUserId == null)
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.OwnerUserId, ownerId));
        if (count != 1) return false;
        _context.ProjectOwnershipAudits.Add(new ProjectOwnershipAudit(projectId, ownerId, actor));
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<Project?> GetByIdAsync(Guid id)
    {
        return await _context.Projects
            .FirstOrDefaultAsync(p => p.Id == id);
    }
    public async Task<Project?> GetByApiKeyHashAsync(string apiKeyHash)
    {
        return await _context.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ApiKeyHash == apiKeyHash);
    }

    public async Task UpdateApiKeyHashAsync(Project project)
    {
        _context.Projects.Update(project);
        await _context.SaveChangesAsync();
    }
}
