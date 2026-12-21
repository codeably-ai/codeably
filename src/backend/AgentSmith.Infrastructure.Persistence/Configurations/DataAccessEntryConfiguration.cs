using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-20-7534f: the access log, read newest first per connection, per PoC and per run. No foreign key: an entry
/// outlives the run and the PoC it names.</summary>
public sealed class DataAccessEntryConfiguration : IEntityTypeConfiguration<DataAccessEntry>
{
    /// <summary>The longest refusal an entry keeps.</summary>
    public const int RefusalLength = 1000; // not a limit: a column width; a longer refusal is cut, the read is refused all the same

    public void Configure(EntityTypeBuilder<DataAccessEntry> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("DataAccessEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Connection).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.Environment).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.CallerKind).HasMaxLength(16);
        builder.Property(e => e.Principal).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.PersonName).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.RunId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.Project).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.AgentId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.Action).HasMaxLength(16);
        builder.Property(e => e.Outcome).HasMaxLength(16);
        builder.Property(e => e.Refusal).HasMaxLength(RefusalLength);
        builder.Property(e => e.RefusalCode).HasMaxLength(64);
        builder.HasIndex(e => new { e.Connection, e.AtTicks });
        builder.HasIndex(e => new { e.PocId, e.AtTicks });
        builder.HasIndex(e => e.RunId);
    }
}
