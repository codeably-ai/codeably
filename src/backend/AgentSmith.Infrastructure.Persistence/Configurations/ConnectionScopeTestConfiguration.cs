using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-21-09b1a: one scope Test per connection, found by its lower-cased name.</summary>
public sealed class ConnectionScopeTestConfiguration : IEntityTypeConfiguration<ConnectionScopeTest>
{
    public void Configure(EntityTypeBuilder<ConnectionScopeTest> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ConnectionScopeTests");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Connection).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(t => t.Fingerprint).HasMaxLength(PersistenceLimits.Sha256Hex);
        builder.Property(t => t.State).HasMaxLength(16);
        builder.Property(t => t.MailboxCode).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(t => t.ProbeCode).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(t => t.By).HasMaxLength(PersistenceLimits.IndexedString);
        builder.HasIndex(t => t.Connection).IsUnique();
    }
}
