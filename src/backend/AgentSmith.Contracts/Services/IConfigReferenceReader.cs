using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-12-06-6e96a: reads the stored config reference graph — every edge the database-backed store recorded on save.
/// The file-backed store records none, so its reader answers an empty list.
/// </summary>
public interface IConfigReferenceReader
{
    Task<IReadOnlyList<ConfigReference>> ReadAllAsync(CancellationToken cancellationToken);
}
