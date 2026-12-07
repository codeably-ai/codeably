using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-06-d153b: the chat threads linked to conversations — one per (Platform, ThreadId), found by dialog and session.</summary>
public sealed class ChatThreadLinkConfiguration : IEntityTypeConfiguration<ChatThreadLink>
{
    public void Configure(EntityTypeBuilder<ChatThreadLink> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ChatThreadLinks");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Platform).HasMaxLength(PendingClarificationConfiguration.PlatformLength);
        builder.Property(e => e.ThreadId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.ChannelId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.DialogId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.SessionId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.Project).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.TicketId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.LinkedBy).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.CardMessageId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.CardProposalId).HasMaxLength(PersistenceLimits.ProposalId);
        builder.HasIndex(e => new { e.Platform, e.ThreadId }).IsUnique();
        builder.HasIndex(e => e.DialogId);
        builder.HasIndex(e => e.SessionId);
    }
}
