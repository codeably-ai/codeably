using System.Security.Cryptography;
using System.Text;

namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-20-7534j: the key of a ticket branch's preview — '&lt;project&gt;-&lt;ticket&gt;' as a DNS label (lower case,
/// every run of other characters one '-'), and when that is longer than <see cref="MaxChars"/> its head and eight hex
/// characters of its SHA-256, so the namespace poc-&lt;key&gt;-preview fits Kubernetes' 63 and two long tickets never share
/// a key by their common head.
/// </summary>
public static class PreviewBranchKeys
{
    /// <summary>The longest key: 'poc-' and '-preview' around it make 63, Kubernetes' bound on a namespace name.</summary>
    public const int MaxChars = PocPreviewNames.MaxNamespaceChars - 12; // not a limit: what the namespace bound leaves

    private const int HashChars = 8; // not a limit: the part of the digest that tells two cut keys apart

    public static string For(string project, string ticketId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(ticketId);
        var slug = Slug($"{project}-{ticketId}");
        if (slug.Length <= MaxChars) return slug;
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(slug)))[..HashChars];
        return $"{slug[..(MaxChars - HashChars - 1)].TrimEnd('-')}-{hash}";
    }

    private static string Slug(string text)
    {
        var slug = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant())
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') slug.Append(c);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        return slug.ToString().Trim('-') is { Length: > 0 } done ? done : "preview";
    }
}
