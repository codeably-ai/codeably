using AgentSmith.Application.Services.Pocs.GitOps;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-21-0b32: the guard placeholders — off unless the commit turned the guard on, the app's secret names
/// never holding the guard's key.</summary>
public sealed class PocPlaceholdersTests
{
    private const string Values = "a: {guard_enabled}\nb: {guard_public}\nc: \"{guard_image}\"\nd: \"{poc_id}\"\ne: \"{dashboard_url}\"\n"
        + "f: \"{data_url}\"\ng: \"{gateway_peer}\"\nh: {app_secrets}\n";

    [Fact]
    public void PocPlaceholders_GuardKey_NotInAppSecrets()
    {
        var seal = PocRenderRig.Seal(secrets: true) with { SecretNames = ["API_KEY", "POC_GUARD_KEY", "DB_URL"], HasGuardKey = true };

        var filled = PocPlaceholders.Fill(Values, PocRenderRig.Input(seal: seal));

        filled.Should().Contain("h: [\"API_KEY\",\"DB_URL\"]").And.NotContain("POC_GUARD_KEY");
    }

    [Fact]
    public void PocPlaceholders_UnadoptedChart_GuardOff()
    {
        var filled = PocPlaceholders.Fill(Values, PocRenderRig.Input());

        filled.Should().Be("a: false\nb: false\nc: \"\"\nd: \"\"\ne: \"\"\nf: \"\"\ng: \"gateway-system\"\nh: []\n");
    }

    [Fact]
    public void PocPlaceholders_GuardOn_FillsEveryValue()
    {
        var input = PocRenderRig.Input() with
        {
            Guard = new PocGuardValues(true, false, "ghcr.io/x/poc-guard@sha256:1", 42, "https://c.example", "https://c.example"),
        };

        var filled = PocPlaceholders.Fill(Values, input);

        filled.Should().Be("a: true\nb: false\nc: \"ghcr.io/x/poc-guard@sha256:1\"\nd: \"42\"\ne: \"https://c.example\"\n"
            + "f: \"https://c.example\"\ng: \"gateway-system\"\nh: []\n");
    }
}
