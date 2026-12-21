using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-20-7534a: the PoC sign-in codes, keyed by their hash; a PoC's are found to drop the expired ones.</summary>
public sealed class PocSignInCodeConfiguration : IEntityTypeConfiguration<PocSignInCode>
{
    /// <summary>The column width of the guard's state (43 characters); the sign-in route refuses a longer one.</summary>
    public const int StateLength = 128; // not a limit: a column width, three times the 43 characters a guard's state takes

    public void Configure(EntityTypeBuilder<PocSignInCode> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PocSignInCodes");
        builder.HasKey(e => e.CodeHash);
        builder.Property(e => e.CodeHash).HasMaxLength(64);
        builder.Property(e => e.Principal).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.Name).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.Email).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.State).HasMaxLength(StateLength).IsRequired();
        builder.HasIndex(e => e.PocId);
    }
}
