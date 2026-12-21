using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-20-7534d: one consent per person, delegated connection and PoC; found by PoC when the PoC is removed.</summary>
public sealed class DelegatedConsentConfiguration : IEntityTypeConfiguration<DelegatedConsent>
{
    public void Configure(EntityTypeBuilder<DelegatedConsent> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("DelegatedConsents");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Principal).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(c => c.Connection).HasMaxLength(PersistenceLimits.IndexedString);
        builder.HasIndex(c => new { c.Principal, c.Connection, c.PocId }).IsUnique();
        builder.HasIndex(c => c.PocId);
    }
}
