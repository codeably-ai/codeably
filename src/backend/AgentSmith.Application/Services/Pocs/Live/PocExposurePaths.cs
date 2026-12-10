using System.Reflection;

namespace AgentSmith.Application.Services.Pocs.Live;

/// <summary>2026-12-10-0e50b: the paths the live check GETs, embedded from Resources/PocLiveCheck/exposure-paths.txt —
/// one per line, blank lines and '#' comments skipped.</summary>
public sealed class PocExposurePaths
{
    private const string Resource = "AgentSmith.Application.Resources.PocLiveCheck.exposure-paths.txt";

    private readonly Lazy<IReadOnlyList<string>> all = new(Load);

    public IReadOnlyList<string> All => all.Value;

    public static IReadOnlyList<string> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. text.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith('/'))];
    }

    private static IReadOnlyList<string> Load()
    {
        using var stream = typeof(PocExposurePaths).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"The live check's path list is not embedded in {Assembly.GetExecutingAssembly().GetName().Name}");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }
}
