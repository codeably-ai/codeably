using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-20-7534d: one grant per person per delegated connection.</summary>
public sealed class DelegatedGrantConfiguration : IEntityTypeConfiguration<DelegatedGrant>
{
    public void Configure(EntityTypeBuilder<DelegatedGrant> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("DelegatedGrants");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Principal).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(g => g.Connection).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(g => g.Scopes).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(g => g.State).HasMaxLength(16);
        builder.HasIndex(g => new { g.Principal, g.Connection }).IsUnique();
    }
}
