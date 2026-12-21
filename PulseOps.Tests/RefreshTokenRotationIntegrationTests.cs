using Microsoft.EntityFrameworkCore;
using PulseOps.Domain.Entities;
using PulseOps.Infrastructure.Data;
using PulseOps.Infrastructure.Repositories;
using Testcontainers.PostgreSql;
using Xunit;
using Xunit.Sdk;

namespace PulseOps.Tests;

public sealed class RefreshTokenRotationIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder().Build();
    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [DockerFact]
    public async Task Concurrent_rotation_consumes_token_once()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options;
        Guid userId;
        await using (var setup = new AppDbContext(options))
        {
            await setup.Database.MigrateAsync();
            var user = User.Create("rotation@example.test", "test-hash");
            setup.Users.Add(user);
            userId = user.Id;
            setup.RefreshTokens.Add(new RefreshToken(userId, "old-hash", DateTime.UtcNow.AddDays(1)));
            await setup.SaveChangesAsync();
        }

        async Task<bool> Rotate(string replacement)
        {
            await using var db = new AppDbContext(options);
            return await new PostgresUserRepository(db).RotateRefreshTokenAsync(
                "old-hash", new RefreshToken(userId, replacement, DateTime.UtcNow.AddDays(1)), DateTime.UtcNow);
        }
        var results = await Task.WhenAll(Rotate("replacement-a"), Rotate("replacement-b"));
        Assert.Single(results.Where(result => result));
        await using var verify = new AppDbContext(options);
        Assert.Equal(2, await verify.RefreshTokens.CountAsync());
        Assert.Single(await verify.RefreshTokens.Where(token => token.RevokedAtUtc != null).ToListAsync());
    }
}

public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "docker", Arguments = "info --format {{.ServerVersion}}",
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process is null) { Skip = "Docker daemon is unavailable."; return; }
            process.WaitForExit(5000);
            if (!process.HasExited || process.ExitCode != 0) Skip = "Docker daemon is unavailable.";
        }
        catch { Skip = "Docker daemon is unavailable."; }
    }
}
