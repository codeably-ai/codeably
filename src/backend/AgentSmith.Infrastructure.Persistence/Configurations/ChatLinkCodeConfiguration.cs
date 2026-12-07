using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-06-d153a: the link codes, keyed by their hash and found per chat account.</summary>
public sealed class ChatLinkCodeConfiguration : IEntityTypeConfiguration<ChatLinkCode>
{
    public void Configure(EntityTypeBuilder<ChatLinkCode> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ChatLinkCodes");
        builder.HasKey(e => e.CodeHash);
        builder.Property(e => e.CodeHash).HasMaxLength(64);
        builder.Property(e => e.Platform).HasMaxLength(PendingClarificationConfiguration.PlatformLength).IsRequired();
        builder.Property(e => e.ChatUserId).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.ChatUserName).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.ConfirmationHash).HasMaxLength(64); // 2026-12-07-8c7f
        builder.HasIndex(e => new { e.Platform, e.ChatUserId });
    }
}
