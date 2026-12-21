using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-20-7534e: the requests for access to a PoC, removed with the PoC; found by PoC and person.</summary>
public sealed class PocAccessRequestConfiguration : IEntityTypeConfiguration<PocAccessRequest>
{
    public void Configure(EntityTypeBuilder<PocAccessRequest> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PocAccessRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Principal).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(r => r.Name).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(r => r.Email).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.State).HasMaxLength(16).IsRequired(); // not a limit: one of three fixed words
        builder.HasIndex(r => new { r.PocId, r.Principal });
        builder.HasOne<Poc>().WithMany().HasForeignKey(r => r.PocId).OnDelete(DeleteBehavior.Cascade);
    }
}
