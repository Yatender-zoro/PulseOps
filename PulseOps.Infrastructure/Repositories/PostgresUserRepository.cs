using Microsoft.EntityFrameworkCore;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using PulseOps.Infrastructure.Data;
namespace PulseOps.Infrastructure.Repositories;
public sealed class PostgresUserRepository(AppDbContext context) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email) => context.Users.SingleOrDefaultAsync(x => x.Email == email.ToLowerInvariant());
    public Task<bool> EmailExistsAsync(string email) => context.Users.AnyAsync(x => x.Email == email.ToLowerInvariant());
    public Task<User?> GetByIdAsync(Guid id) => context.Users.FindAsync(id).AsTask();
    public async Task AddAsync(User user) { context.Users.Add(user); await context.SaveChangesAsync(); }
    public async Task AddRefreshTokenAsync(RefreshToken token) { context.RefreshTokens.Add(token); await context.SaveChangesAsync(); }
    public Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash) => context.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == tokenHash);
    public async Task RevokeRefreshTokenAsync(RefreshToken token, string? replacementHash = null) { token.Revoke(replacementHash); await context.SaveChangesAsync(); }
    public async Task<bool> RotateRefreshTokenAsync(string tokenHash, RefreshToken replacement, DateTime now)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var consumed = await context.RefreshTokens.Where(t => t.TokenHash == tokenHash && t.RevokedAtUtc == null && t.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.RevokedAtUtc, now).SetProperty(t => t.ReplacedByTokenHash, replacement.TokenHash));
        if (consumed != 1) return false;
        context.RefreshTokens.Add(replacement);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }
    public async Task RevokeActiveRefreshTokenAsync(string tokenHash, DateTime now) =>
        await context.RefreshTokens.Where(t => t.TokenHash == tokenHash && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.RevokedAtUtc, now));
}
