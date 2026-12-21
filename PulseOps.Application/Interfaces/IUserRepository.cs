using PulseOps.Domain.Entities;
namespace PulseOps.Application.Interfaces;
public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByIdAsync(Guid id);
    Task AddAsync(User user);
    Task AddRefreshTokenAsync(RefreshToken token);
    Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash);
    Task RevokeRefreshTokenAsync(RefreshToken token, string? replacementHash = null);
    Task<bool> EmailExistsAsync(string email);
    Task<bool> RotateRefreshTokenAsync(string tokenHash, RefreshToken replacement, DateTime now);
    Task RevokeActiveRefreshTokenAsync(string tokenHash, DateTime now);
}
