using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-20-7534b: a PoC's connections — one row per connection per PoC, found by connection for the delete refusal.</summary>
public sealed class PocConnectionConfiguration : IEntityTypeConfiguration<PocConnection>
{
    public void Configure(EntityTypeBuilder<PocConnection> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PocConnections");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Connection).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(c => c.AssignedBy).HasMaxLength(PersistenceLimits.IndexedString);
        builder.HasIndex(c => new { c.PocId, c.Connection }).IsUnique();
        builder.HasIndex(c => c.Connection);
    }
}
