using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>
/// 2026-12-21-20d2: Previews — one row per PoC at most (a unique PocId; SQL Server filters the unique index over the nullable
/// column to IS NOT NULL, SQLite and PostgreSQL allow several NULLs, so branch rows never collide), deleted with its PoC by
/// the foreign key's cascade. The widths are the ones the Pocs.Preview* columns had. 2026-12-20-7534j: a branch preview's
/// place, and one per (Project, Ticket) — unique the same way, so PoC rows (both null) never collide.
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
        builder.Property(p => p.Project).HasMaxLength(Models.PersistenceLimits.IndexedString); // 2026-12-20-7534j
        builder.Property(p => p.Ticket).HasMaxLength(Models.PersistenceLimits.IndexedString);
        builder.Property(p => p.Branch).HasMaxLength(256); // not a limit: codeably/ and a ticket id
        builder.Property(p => p.Repo).HasMaxLength(256); // not a limit: a repository name
        builder.Property(p => p.Folder).HasMaxLength(512); // not a limit: a folder path
        builder.Property(p => p.Target).HasMaxLength(63); // not a limit: a PoC target name, as Pocs.Target
        builder.Property(p => p.Key).HasMaxLength(64); // not a limit: PreviewBranchKeys.MaxChars fits
        builder.HasIndex(p => p.PocId).IsUnique();
        builder.HasIndex(p => new { p.Project, p.Ticket }).IsUnique(); // 7534j: one branch preview per ticket
        builder.HasOne<Poc>().WithOne(p => p.Preview).HasForeignKey<Preview>(p => p.PocId).OnDelete(DeleteBehavior.Cascade);
    }
}
