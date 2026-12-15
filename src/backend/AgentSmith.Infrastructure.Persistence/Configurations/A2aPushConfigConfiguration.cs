using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-15-4d80c: the A2A push configs — one id per task and registrant (unique), listed by task and registrant, swept by conversation.</summary>
public sealed class A2aPushConfigConfiguration : IEntityTypeConfiguration<A2aPushConfig>
{
    /// <summary>The Url column's width; a longer webhook address is refused before it is stored.</summary>
    public const int UrlLength = 2048; // not a limit: the column width of a webhook address

    /// <summary>The AuthScheme column's width (Bearer, Basic, or a client's own word).</summary>
    public const int SchemeLength = 64; // not a limit: the column width of an HTTP authentication scheme

    public void Configure(EntityTypeBuilder<A2aPushConfig> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("A2aPushConfigs");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.ConfigId).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.SessionId).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.DialogId).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.Url).HasMaxLength(UrlLength).IsRequired();
        builder.Property(e => e.AuthScheme).HasMaxLength(SchemeLength);
        builder.Property(e => e.Registrant).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        // Every lookup is one conversation's configs of one registrant; the sweep on delete is by conversation.
        builder.HasIndex(e => new { e.SessionId, e.Registrant, e.ConfigId }).IsUnique();
    }
}
