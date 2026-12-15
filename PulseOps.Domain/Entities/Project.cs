namespace PulseOps.Domain.Entities;

public sealed class Project
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string ApiKeyHash { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    private Project() { }
    private Project(string name, string description, string apiKeyHash)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        ApiKeyHash = apiKeyHash;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public static Project Create(string name, string description,string apiKeyHash)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Project name is required.");
        if (string.IsNullOrWhiteSpace(apiKeyHash))
            throw new ArgumentException("API key hash is required.");

        return new Project(name.Trim(), description?.Trim() ?? "",apiKeyHash);
    }

    public void RotateApiKeyHash(string apiKeyHash)
    {
        if (string.IsNullOrWhiteSpace(apiKeyHash))
            throw new ArgumentException("API key hash is required.");

        ApiKeyHash = apiKeyHash;
    }
}
