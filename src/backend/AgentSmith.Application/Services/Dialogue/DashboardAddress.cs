using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Dialogue;

/// <summary>
/// 2026-12-21-4b12: the one reader of dialogue.dashboard_url. A set value is the address; an empty one falls back to the
/// single origin CODEABLY_DASHBOARD_ORIGIN names once loopback, localhost and 0.0.0.0 are dropped (an entry with a path
/// gives its origin). None, or several, leave no address with the reason — several would send a sign-in to a guess.
/// Supersedes p0461's dashboard_url-only choice; the CORS default localhost never becomes a link.
/// </summary>
public sealed class DashboardAddress(DashboardOriginSetting origins)
{
    /// <summary>How a refusal names the two places the address is set.</summary>
    public const string Keys = $"dialogue.dashboard_url (or {DashboardOriginSetting.Variable})";

    public DashboardAddressResolution Of(DialogueGlobalConfig dialogue)
    {
        ArgumentNullException.ThrowIfNull(dialogue);
        if (dialogue.DashboardUrl?.Trim().TrimEnd('/') is { Length: > 0 } set) return new(set, DashboardAddressSources.Setting, null);
        var found = Origins(origins.Value);
        return found.Count switch
        {
            1 => new(found[0], DashboardAddressSources.Environment, null),
            0 => new(null, DashboardAddressSources.None, $"neither dialogue.dashboard_url nor a non-loopback origin in {DashboardOriginSetting.Variable} is set"),
            _ => new(null, DashboardAddressSources.None, $"{DashboardOriginSetting.Variable} names several origins ({string.Join(", ", found)}); "
                + "set dialogue.dashboard_url to the one people open"),
        };
    }

    /// <summary>The address alone; null when there is none.</summary>
    public string? AddressOf(DialogueGlobalConfig dialogue) => Of(dialogue).Address;

    private static List<string> Origins(string? value) =>
        (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Public).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static string? Public(string entry) =>
        Uri.TryCreate(entry, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && !uri.IsLoopback
        && !uri.Host.TrimEnd('.').Equals("localhost", StringComparison.OrdinalIgnoreCase) && uri.Host is not ("0.0.0.0" or "[::]")
        && uri.UserInfo.Length == 0
            ? uri.GetLeftPart(UriPartial.Authority) : null;
}
