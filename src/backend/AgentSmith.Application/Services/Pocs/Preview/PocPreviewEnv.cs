using System.Globalization;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the plain environment of the preview's dev server, rendered as its ConfigMap poc-config — POC_DEV=1,
/// POC_FRAME_ANCESTORS (who may frame it), POC_SYNC_MAX_BYTES (pocs.preview.sync_max_bytes) and, for a PoC that keeps data in
/// a database, DB_PROVIDER. Its secrets (sync token, view key, DB_URL, DB_SCHEMA) are sealed, never here.
/// </summary>
public sealed class PocPreviewEnv
{
    private static readonly DateTimeOffset Fixed = DateTimeOffset.UnixEpoch; // not rendered: keeps equal input equal

    public IReadOnlyList<PocPlainVariable> For(PocPreviewSubject poc, PocTargetConfig target, PocPreviewPlan plan, PocPreviewConfig preview)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(preview);
        var env = new List<PocPlainVariable>
        {
            Of(PocPreviewSecretNames.Dev, "1"), Of(PocPreviewSecretNames.FrameAncestors, plan.FrameAncestors),
            Of(PocPreviewSecretNames.SyncMaxBytes, preview.SyncMaxBytes.ToString(CultureInfo.InvariantCulture)),
        };
        if (PocDatabaseKinds.AsksForDatabase(poc.DatabaseKind) && target.Database is { } database)
            env.Add(Of(PocDatabaseVariables.Provider, PocDatabaseProviders.AppName(database.Provider)));
        return env;
    }

    private static PocPlainVariable Of(string name, string value) => new(name, value, PocPreviewSecrets.Actor, Fixed);
}
