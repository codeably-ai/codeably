using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>
/// 2026-12-06-d153d: keyed by (Platform, ThreadId). ThreadId is wide because a Teams conversation id is far longer than
/// a Slack thread ts. The platform width is the one every chat table uses.
/// </summary>
public sealed class FrontDeskThreadConfiguration : IEntityTypeConfiguration<FrontDeskThread>
{
    public const int PlatformLength = 32; // not a limit: a column width the migrations fix, as every chat table's platform
    public const int ThreadIdLength = 400; // not a limit: a column width the migrations fix
    public const int TokenLength = 32; // not a limit: the width of a Guid in its 32-digit form

    public void Configure(EntityTypeBuilder<FrontDeskThread> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("FrontDeskThreads");
        builder.HasKey(e => new { e.Platform, e.ThreadId });
        builder.Property(e => e.Platform).HasMaxLength(PlatformLength);
        builder.Property(e => e.ThreadId).HasMaxLength(ThreadIdLength);
        builder.Property(e => e.ClaimToken).HasMaxLength(TokenLength);
    }
}
