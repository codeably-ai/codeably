using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-14-666cb: the sketch share links — found by their token (unique), listed by their conversation.</summary>
public sealed class SketchShareConfiguration : IEntityTypeConfiguration<SketchShare>
{
    /// <summary>A token is 32 random bytes as base64url: 43 characters.</summary>
    public const int TokenLength = 64; // not a limit: the column width of a token the server mints (43 characters)

    public void Configure(EntityTypeBuilder<SketchShare> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("SketchShares");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Token).HasMaxLength(TokenLength).IsRequired();
        builder.Property(e => e.SessionId).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.SetId).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.CreatedBy).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.RevokedBy).HasMaxLength(PersistenceLimits.IndexedString);
        builder.HasIndex(e => e.Token).IsUnique();
        builder.HasIndex(e => e.SessionId);
    }
}
