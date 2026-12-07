using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Services;

/// <summary>2026-12-07-77d3b: tests an unsaved PoC target database block — its values, its admin secret from the secrets
/// catalog, and whether the server reaches the database with it (the version it answers). Nothing is created.</summary>
public interface IPocDatabaseDraftCheck
{
    Task<DraftCheckReport> RunAsync(PocDatabaseCheckRequest request, CancellationToken cancellationToken);
}
