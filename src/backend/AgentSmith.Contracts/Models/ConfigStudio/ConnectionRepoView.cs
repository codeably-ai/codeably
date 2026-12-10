namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>One discovered repo: name + the provider-reported default branch. 2026-12-10-110b: and its clone URL as the host
/// reports it, without a user part (Azure DevOps reports 'https://org@dev.azure.com/…'), so a pick of it names the repo's
/// address only; empty when discovery recorded none.</summary>
public sealed record ConnectionRepoView(string Name, string? DefaultBranch, string Url = "")
{
    /// <summary>The clone URL without its user part; a value that is no absolute URL (an scp-like git@host:path) is kept.</summary>
    public static string WithoutUser(string? url)
    {
        var value = url?.Trim() ?? string.Empty;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.UserInfo)) return value;
        return new UriBuilder(uri) { UserName = string.Empty, Password = string.Empty }.Uri.AbsoluteUri;
    }
}
