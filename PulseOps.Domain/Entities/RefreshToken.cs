namespace PulseOps.Domain.Entities;

public sealed class RefreshToken
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    private RefreshToken() { }
    public RefreshToken(Guid userId, string tokenHash, DateTime expiresAtUtc)
    {
        Id = Guid.NewGuid(); UserId = userId; TokenHash = tokenHash; CreatedAtUtc = DateTime.UtcNow; ExpiresAtUtc = expiresAtUtc;
    }
    public bool IsActive(DateTime now) => RevokedAtUtc is null && ExpiresAtUtc > now;
    public void Revoke(string? replacementHash = null) { RevokedAtUtc = DateTime.UtcNow; ReplacedByTokenHash = replacementHash; }
}
