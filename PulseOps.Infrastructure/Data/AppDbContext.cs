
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
        });
    }
}
