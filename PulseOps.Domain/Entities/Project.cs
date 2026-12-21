namespace PulseOps.Domain.Entities;

public sealed class Project
{
    public Guid Id { get; private set; }
    public Guid? OwnerUserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string ApiKeyHash { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    private Project() { }
    private Project(string name, string description, string apiKeyHash, Guid? ownerUserId = null)
    {
        Id = Guid.NewGuid();
        OwnerUserId = ownerUserId;
        Name = name;
        Description = description;
        ApiKeyHash = apiKeyHash;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public static Project Create(string name, string description,string apiKeyHash)
        => CreateForOwner(name, description, apiKeyHash, null);

    public static Project CreateForOwner(string name, string description, string apiKeyHash, Guid? ownerUserId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Project name is required.");
        if (string.IsNullOrWhiteSpace(apiKeyHash))
            throw new ArgumentException("API key hash is required.");

        return new Project(name.Trim(), description?.Trim() ?? "", apiKeyHash, ownerUserId);
    }

    public void AssignOwner(Guid userId) { if (userId == Guid.Empty) throw new ArgumentException("User ID is required."); OwnerUserId = userId; }
    public void UpdateDetails(string name, string description) { if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Project name is required."); Name = name.Trim(); Description = description?.Trim() ?? ""; }

    public void RotateApiKeyHash(string apiKeyHash)
    {
        if (string.IsNullOrWhiteSpace(apiKeyHash))
            throw new ArgumentException("API key hash is required.");

        ApiKeyHash = apiKeyHash;
    }
}
