
using Microsoft.EntityFrameworkCore;
using PulseOps.Domain.Entities;

namespace PulseOps.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<ProjectOwnershipAudit> ProjectOwnershipAudits => Set<ProjectOwnershipAudit>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Event>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.EventType)
                .IsRequired();

            entity.Property(e => e.Payload)
                .HasColumnType("jsonb")
                .IsRequired();

            entity.HasOne<Project>()
                .WithMany()
                .HasForeignKey(e => e.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Project>(entity =>
        {
            entity.Property(p => p.ApiKeyHash)
                .IsRequired();

            entity.HasIndex(p => p.ApiKeyHash)
                .IsUnique();
            entity.HasOne<User>().WithMany().HasForeignKey(p => p.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(p => p.OwnerUserId);
        });
        modelBuilder.Entity<User>(entity => { entity.HasKey(u => u.Id); entity.HasIndex(u => u.Email).IsUnique(); entity.Property(u => u.Email).IsRequired(); entity.Property(u => u.PasswordHash).IsRequired(); });
        modelBuilder.Entity<RefreshToken>(entity => { entity.HasKey(t => t.Id); entity.HasIndex(t => t.TokenHash).IsUnique(); entity.HasIndex(t => t.UserId); entity.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade); });
        modelBuilder.Entity<ProjectOwnershipAudit>(entity => { entity.HasKey(a => a.Id); entity.HasIndex(a => a.ProjectId); entity.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict); });
    }
}
