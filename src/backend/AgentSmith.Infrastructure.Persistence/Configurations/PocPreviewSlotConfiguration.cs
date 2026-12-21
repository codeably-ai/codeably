using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-07-77d3e: PocPreviewSlots — one row, created by the first wake or the sleeper's first recount
/// (not seeded: a data archive is written into an empty database only).</summary>
public sealed class PocPreviewSlotConfiguration : IEntityTypeConfiguration<PocPreviewSlot>
{
    public void Configure(EntityTypeBuilder<PocPreviewSlot> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PocPreviewSlots");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Project).HasMaxLength(Models.PersistenceLimits.IndexedString); // 2026-12-20-7534j
        builder.HasIndex(s => s.Project).IsUnique();
    }
}
