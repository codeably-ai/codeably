using AgentSmith.Infrastructure.Persistence.Configurations;
using AgentSmith.Infrastructure.Persistence.Models;

namespace AgentSmith.Server.Services.A2a;

/// <summary>2026-12-15-4d80c: the widths of the A2aPushConfigs columns a webhook's fields are stored in, so a create
/// refuses a value that would not fit rather than failing at the insert.</summary>
internal static class A2aPushColumns
{
    public const int Url = A2aPushConfigConfiguration.UrlLength; // not a limit: the Url column's width
    public const int Scheme = A2aPushConfigConfiguration.SchemeLength; // not a limit: the AuthScheme column's width
    public const int Id = PersistenceLimits.IndexedString; // not a limit: the ConfigId column's width
}
