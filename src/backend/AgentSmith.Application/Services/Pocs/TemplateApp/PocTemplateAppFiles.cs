using System.Text;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.TemplateApp;

/// <summary>
/// 2026-12-07-77d3a: the PoC template app codeably ships (React + Vite web, NestJS api, one Dockerfile), embedded from
/// Resources/PocTemplateApp with its tree kept in the resource names. DESIGN.md is the installation's theme.design_md
/// when one is set, the template's neutral one otherwise — theme.design_md already is the installation's design.md.
/// </summary>
public sealed class PocTemplateAppFiles
{
    public const string DesignFile = "DESIGN.md";
    public const string VersionFile = "TEMPLATE_VERSION";

    private const string Prefix = "AgentSmith.Application.Resources.PocTemplateApp/";

    private static readonly Lazy<IReadOnlyList<PocTemplateAppFile>> Embedded = new(Read);

    /// <summary>Every file of the template, in path order, DESIGN.md taken from <paramref name="theme"/> when it is set.</summary>
    public IReadOnlyList<PocTemplateAppFile> Files(ThemeConfig? theme) => WithDesign(Embedded.Value, theme);

    /// <summary>2026-12-09-06d8: <paramref name="files"/> with DESIGN.md at the root replaced by the installation's
    /// theme.design_md when a theme is active, added when the files carry none; unchanged without a theme.</summary>
    public static IReadOnlyList<PocTemplateAppFile> WithDesign(IReadOnlyList<PocTemplateAppFile> files, ThemeConfig? theme)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (theme is null || !theme.IsActive()) return files;
        var design = new PocTemplateAppFile(DesignFile, Encoding.UTF8.GetBytes(theme.DesignMd));
        return [.. files.Where(f => f.Path != DesignFile).Append(design).OrderBy(f => f.Path, StringComparer.Ordinal)];
    }

    /// <summary>The template's version, from its TEMPLATE_VERSION file.</summary>
    public string Version() =>
        Encoding.UTF8.GetString(Embedded.Value.Single(f => f.Path == VersionFile).Bytes).Trim();

    private static IReadOnlyList<PocTemplateAppFile> Read()
    {
        var assembly = typeof(PocTemplateAppFiles).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(name => new PocTemplateAppFile(name[Prefix.Length..].Replace('\\', '/'), Bytes(assembly, name)))
            .OrderBy(f => f.Path, StringComparer.Ordinal)];
    }

    private static byte[] Bytes(System.Reflection.Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The template app file '{name}' is not embedded");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
