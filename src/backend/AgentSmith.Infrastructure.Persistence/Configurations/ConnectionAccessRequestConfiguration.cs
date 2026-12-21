using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-21-09b1b: mailbox access requests, found per connection and requester and listed by state. No foreign
/// key: a connection lives in the config catalog, and a request outlives the PoC it was asked from.</summary>
public sealed class ConnectionAccessRequestConfiguration : IEntityTypeConfiguration<ConnectionAccessRequest>
{
    public void Configure(EntityTypeBuilder<ConnectionAccessRequest> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ConnectionAccessRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Connection).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.Principal).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.Name).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.AnsweredBy).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.State).HasMaxLength(16);
        builder.HasIndex(r => new { r.Connection, r.Principal });
        builder.HasIndex(r => r.State);
    }
}
