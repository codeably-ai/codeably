using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-06-d153a: the chat links, keyed by (Platform, ChatUserId) — one link per chat account.</summary>
public sealed class ChatIdentityLinkConfiguration : IEntityTypeConfiguration<ChatIdentityLink>
{
    public void Configure(EntityTypeBuilder<ChatIdentityLink> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ChatIdentityLinks");
        builder.HasKey(e => new { e.Platform, e.ChatUserId });
        builder.Property(e => e.Platform).HasMaxLength(PendingClarificationConfiguration.PlatformLength);
        builder.Property(e => e.ChatUserId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.Subject).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.TokenId).HasMaxLength(32).IsRequired();
        builder.HasIndex(e => e.TokenId);
    }
}
