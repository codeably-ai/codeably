using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// 2026-12-06-6e96a: the file-backed store's reference reader. codeably.yml stores no reference rows, so there are none.
/// </summary>
public sealed class FileConfigReferenceReader : IConfigReferenceReader
{
    public Task<IReadOnlyList<ConfigReference>> ReadAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ConfigReference>>([]);
}
