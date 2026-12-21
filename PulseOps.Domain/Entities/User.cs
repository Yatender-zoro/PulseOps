namespace PulseOps.Domain.Entities;

public sealed class User
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    private User() { }
    private User(string email, string passwordHash)
    {
        Id = Guid.NewGuid(); Email = email; PasswordHash = passwordHash; CreatedAtUtc = DateTime.UtcNow;
    }
    public static User Create(string email, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Email and password hash are required.");
        return new User(email.Trim().ToLowerInvariant(), passwordHash);
    }
    public void SetPasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.");
        PasswordHash = passwordHash;
    }
}
