using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>
/// 2026-12-21-20d2: Previews — one row per PoC at most (a unique PocId; SQL Server filters the unique index over the nullable
/// column to IS NOT NULL, SQLite and PostgreSQL allow several NULLs, so branch rows never collide), deleted with its PoC by
/// the foreign key's cascade. The widths are the ones the Pocs.Preview* columns had.
/// </summary>
public sealed class PreviewConfiguration : IEntityTypeConfiguration<Preview>
{
    public void Configure(EntityTypeBuilder<Preview> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("Previews");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Kind).HasMaxLength(16); // not a limit, one of two fixed words
        builder.Property(p => p.State).HasMaxLength(16); // not a limit, one of PocPreviewStates
        builder.Property(p => p.TemplateVersion).HasMaxLength(32); // not a limit, a semantic version
        builder.Property(p => p.RunId).HasMaxLength(Models.PersistenceLimits.IndexedString);
        builder.Property(p => p.Origin).HasMaxLength(256); // not a limit, one URL origin
        builder.Property(p => p.Rendered).HasMaxLength(512); // not a limit, a host, an origin and a stamp
        builder.HasIndex(p => p.PocId).IsUnique();
        builder.HasOne<Poc>().WithOne(p => p.Preview).HasForeignKey<Preview>(p => p.PocId).OnDelete(DeleteBehavior.Cascade);
    }
}
