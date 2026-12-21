namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-20-7534a: who a PoC's guard lets in (Pocs.SignInMode) — everyone of the installation's directory who signs in
/// (tenant), the people it names (named: its makers and, since 2026-12-20-7534e, its viewers), or anyone without signing in
/// (public, set only by pocs.admin). A new PoC is named; a PoC created before the column existed is tenant.
/// </summary>
public static class PocSignInModes
{
    public const string Tenant = "tenant";
    public const string Named = "named";
    public const string Public = "public";

    /// <summary>The mode of a new PoC.</summary>
    public const string Default = Named;

    public static IReadOnlyList<string> All { get; } = [Tenant, Named, Public];

    public static bool IsMode(string? mode) => mode is not null && All.Contains(mode, StringComparer.Ordinal);

    /// <summary>Whether a viewer signs in before the guard lets them through.</summary>
    public static bool SignsIn(string? mode) => !string.Equals(mode, Public, StringComparison.Ordinal);
}
