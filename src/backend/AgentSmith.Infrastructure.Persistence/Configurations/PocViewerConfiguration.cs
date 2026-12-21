using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-20-7534e: a PoC's viewers, removed with the PoC; found by PoC and, for the maker candidates, by person.</summary>
public sealed class PocViewerConfiguration : IEntityTypeConfiguration<PocViewer>
{
    public void Configure(EntityTypeBuilder<PocViewer> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PocViewers");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Principal).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(v => v.Email).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(v => v.Name).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(v => v.AddedBy).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.HasIndex(v => v.PocId);
        builder.HasIndex(v => v.Principal);
        builder.HasOne<Poc>().WithMany().HasForeignKey(v => v.PocId).OnDelete(DeleteBehavior.Cascade);
    }
}
