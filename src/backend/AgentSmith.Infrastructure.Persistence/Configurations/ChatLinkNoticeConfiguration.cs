using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-06-d153a: the channel lines sent, keyed by (Platform, ChatUserId) — at most one per chat account.</summary>
public sealed class ChatLinkNoticeConfiguration : IEntityTypeConfiguration<ChatLinkNotice>
{
    public void Configure(EntityTypeBuilder<ChatLinkNotice> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ChatLinkNotices");
        builder.HasKey(e => new { e.Platform, e.ChatUserId });
        builder.Property(e => e.Platform).HasMaxLength(PendingClarificationConfiguration.PlatformLength);
        builder.Property(e => e.ChatUserId).HasMaxLength(PersistenceLimits.IndexedString);
    }
}
