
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
