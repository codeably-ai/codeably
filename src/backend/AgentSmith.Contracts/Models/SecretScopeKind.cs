namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35a: whose a stored secret value is.</summary>
public enum SecretScopeKind
{
    /// <summary>The installation's — a catalog secret.</summary>
    Installation,

    /// <summary>One PoC's — a variable of that PoC (2026-11-23-933dg).</summary>
    Poc,

    /// <summary>One project's — keyed by its config row (2026-11-30-9f35a).</summary>
    Project,

    /// <summary>One PoC's preview app — its sync token, view key and preview schema (2026-12-07-77d3e).</summary>
    PocPreview,

    /// <summary>One A2A push notification config — its credentials and token, keyed by its row (2026-12-15-4d80c).</summary>
    A2aPush,

    /// <summary>One PoC's guard — its POC_GUARD_KEY (2026-12-20-7534a).</summary>
    PocGuard,

    /// <summary>One person's delegated grant — its refresh token, keyed by its row (2026-12-20-7534d).</summary>
    Delegated,
    /// <summary>One branch preview — its sync token and view key, keyed by its Previews row (2026-12-20-7534j).</summary>
    Preview,
}
