using System.Text;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Tests.Prompts;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Scan;

/// <summary>
/// 2026-12-16-9803: the internal-ip-access pattern AS THE PINNED CATALOG SHIPS IT (patterns/ssrf.yaml read from the
/// tarball, not a copy) needs a whole private address. Before v5.54.1 any '10.' matched, so every decimal in SVG path
/// data was a note — 12,876 of them in one upload.
/// </summary>
public sealed class PocShippedIpPatternTests : IDisposable
{
    private readonly PocPatternsDirectory _dir = new(PocPatternsDirectory.Secrets, ("ssrf", PackagedMaster.ReadEntry("patterns/ssrf.yaml")));

    [Theory]
    [InlineData("<path d=\"M469.37 188.48c12.05 0 16.98 10.5 29.03 7.44\"/>")]
    [InlineData("<path d=\"M0 0c0-10.1.2.3 1 1z\"/>")]
    [InlineData("version 10.0.0.256 and 172.15.1.5")]
    public void Scan_SvgPathNumbers_NoInternalIpHit(string line) =>
        Hits("assets/flag.svg", line).Should().BeEmpty();

    [Theory]
    [InlineData("fetch(\"http://10.1.2.3:8080/x\")")]
    [InlineData("host: \"192.168.0.12\"")]
    [InlineData("const api = 'https://172.20.1.5/v1';")]
    public void Scan_PrivateAddressInUrl_InternalIpHit(string line) =>
        Hits("src/api.ts", line).Should().ContainSingle();

    private IEnumerable<AgentSmith.Contracts.Pocs.PocPatternHit> Hits(string path, string line) =>
        _dir.Scan().Scan([new ReferenceSetFile(path, Encoding.UTF8.GetBytes(line))]).Hits
            .Where(h => h.PatternId == "internal-ip-access");

    public void Dispose() => _dir.Dispose();
}
