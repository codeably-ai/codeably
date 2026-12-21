using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-21-09b1b: mailbox access requests, found per connection and requester and listed by state. No foreign
/// key: a connection lives in the config catalog, and a request outlives the PoC it was asked from. Review fix 2026-12-21:
/// at most one open request per connection and requester, a unique index filtered to the open state, so two concurrent
/// filings cannot both pass the repository's check; the filter is quoted per provider, and MySQL, without a partial index,
/// keeps to the check alone.</summary>
public sealed class ConnectionAccessRequestConfiguration(string? providerName) : IEntityTypeConfiguration<ConnectionAccessRequest>
{
    public const string OneOpenIndex = "IX_ConnectionAccessRequests_OneOpen";

    private const string SqlServerProvider = "Microsoft.EntityFrameworkCore.SqlServer";
    private const string MySqlProvider = "Pomelo.EntityFrameworkCore.MySql";

    public void Configure(EntityTypeBuilder<ConnectionAccessRequest> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ConnectionAccessRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Connection).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.Principal).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.Name).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.AnsweredBy).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(r => r.State).HasMaxLength(16);
        builder.HasIndex(r => new { r.Connection, r.Principal });
        builder.HasIndex(r => r.State);
        if (providerName == MySqlProvider) return;
        builder.HasIndex(r => new { r.Connection, r.Principal }, OneOpenIndex).IsUnique().HasFilter(providerName == SqlServerProvider
            ? $"[State] = '{ConnectionAccessRequestStates.Open}'" : $"\"State\" = '{ConnectionAccessRequestStates.Open}'");
    }
}
