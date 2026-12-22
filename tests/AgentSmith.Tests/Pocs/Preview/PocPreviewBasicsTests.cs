using AgentSmith.Tests.TestSupport;
using System.Formats.Tar;
using System.Security.Cryptography;
using System.Text;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>2026-12-07-77d3e: the preview's names, states, settings, secret scope, view token, sync body, file header, frame
/// ancestors, plain environment and dev image.</summary>
public sealed class PocPreviewBasicsTests
{
    [Fact]
    public void Names_AreThePocsWithTheSuffix()
    {
        (PocPreviewNames.Namespace("shop"), PocPreviewNames.Application("shop"), PocPreviewNames.Address("shop"), PocPreviewNames.File("shop"))
            .Should().Be(("poc-shop-preview", "poc-shop-preview", "shop-preview", "shop-preview"));
        (PocPreviewNames.EndsWithSuffix("shop-preview"), PocPreviewNames.EndsWithSuffix("preview-shop")).Should().Be((true, false));
    }

    // The longest address a PoC may take still leaves room for '-preview' inside one 63-character DNS label.
    [Fact]
    public void AddressRules_TheLongestAddressPlusTheSuffix_FitsOneDnsLabel() =>
        (AgentSmith.Application.Services.Pocs.PocNameProposal.MaxNameChars + PocPreviewNames.Suffix.Length).Should().BeLessThanOrEqualTo(63);

    [Theory]
    [InlineData(PocPreviewStates.Waking, true, false)]
    [InlineData(PocPreviewStates.Syncing, true, false)]
    [InlineData(PocPreviewStates.Awake, true, true)]
    [InlineData(PocPreviewStates.Unsynced, true, true)]
    [InlineData(PocPreviewStates.Failed, true, false)]
    [InlineData(PocPreviewStates.Asleep, false, false)]
    [InlineData(null, false, false)]
    public void States_HoldASlotWhileUp_OrWaking_OrFailed(string? state, bool holds, bool up) =>
        (PocPreviewStates.HoldsSlot(state), PocPreviewStates.IsUp(state)).Should().Be((holds, up));

    // 2026-12-10-0bcea: a wake is under way while it renders, commits and follows (waking) and while it syncs (syncing).
    [Theory]
    [InlineData(PocPreviewStates.Waking, true)]
    [InlineData(PocPreviewStates.Syncing, true)]
    [InlineData(PocPreviewStates.Awake, false)]
    [InlineData(PocPreviewStates.Failed, false)]
    [InlineData(null, false)]
    public void States_IsWaking_WhileItRendersFollowsOrSyncs(string? state, bool waking) =>
        PocPreviewStates.IsWaking(state).Should().Be(waking);

    [Fact]
    public void Config_TheDefaults_Pass_AndEachBoundIsNamedWithItsKey()
    {
        new PocPreviewConfig().Problems().Should().BeEmpty();
        var wrong = new PocPreviewConfig
        {
            IdleSeconds = 10, WakeDeadlineSeconds = 5000, MaxAwake = 0, SyncMaxBytes = 10, MemoryLimit = "lots", StorageLimit = "2 Gi",
            CheckTimeoutSeconds = 5,
        };

        wrong.Problems().Select(p => p.Split(' ')[0]).Should().Equal(PocPreviewConfig.IdleSecondsKey, PocPreviewConfig.WakeDeadlineSecondsKey,
            PocPreviewConfig.MaxAwakeKey, PocPreviewConfig.SyncMaxBytesKey, PocPreviewConfig.CheckTimeoutSecondsKey,
            PocPreviewConfig.MemoryLimitKey, PocPreviewConfig.StorageLimitKey);
    }

    [Fact]
    public void PocsConfig_NamesThePreviewsProblems()
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Preview.MaxAwake = 0;

        pocs.Problems().Should().ContainSingle().Which.Should().StartWith(PocPreviewConfig.MaxAwakeKey);
    }

    [Fact]
    public void SecretScope_PocPreview_RoundTripsApartFromThePocsScope()
    {
        var scope = SecretScope.PocPreview(42);

        (scope.Kind, scope.Text, scope.PocId).Should().Be((SecretScopeKind.PocPreview, "poc-preview:42", (long?)null));
        SecretScope.Parse("poc-preview:42").Should().Be(scope);
        SecretScope.Parse("poc:42").Should().NotBe(scope);
    }

    [Fact]
    public void ViewToken_IsTheExpiryAndItsHmac_AsTheDevServerVerifies()
    {
        var now = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        var (token, expires) = new PocPreviewViewToken(new FixedClock(now)).Sign("view-key");

        expires.Should().Be(now + PocPreviewViewToken.Lifetime);
        var (exp, mac) = (token.Split('.')[0], token.Split('.')[1]);
        exp.Should().Be(expires.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
        var expected = Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes("view-key"), Encoding.UTF8.GetBytes("view:" + exp)))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        mac.Should().Be(expected);
        PocPreviewViewToken.Url("shop-preview.poc.example.internal", token)
            .Should().Be($"https://shop-preview.poc.example.internal/?codeably_view={Uri.EscapeDataString(token)}");
    }

    [Fact]
    public void Tar_CarriesTheChangedFiles_AndTheDeleteList()
    {
        var body = new PocPreviewTar().Build([new ReferenceSetFile("src/app.js", "x"u8.ToArray())], ["src/old.js", "README.md"]);

        var entries = Read(body);
        entries.Keys.Should().Equal("src/app.js", PocPreviewTar.DeleteList);
        entries[PocPreviewTar.DeleteList].Should().Be("src/old.js\nREADME.md\n");
        Read(new PocPreviewTar().Build([new ReferenceSetFile("a.txt", "a"u8.ToArray())], [])).Keys.Should().Equal("a.txt");
    }

    [Fact]
    public void File_IsOurs_OnlyUnderItsOwnHeader()
    {
        var file = new PocPreviewFile();
        var text = file.Compose("shop", [], []);

        (file.IsOurs(text, "shop"), file.IsOurs(text, "cart"), file.IsOurs("# agent-smith: shop\n", "shop")).Should().Be((true, false, false));
        file.Header("shop").Should().Contain("preview app of PoC shop");
    }

    // 2026-12-21-4b12: the env origin comes after the remembered one, so a second dashboard origin keeps its frame.
    [Fact]
    public void Frame_EnvOrigin_AfterTheRememberedOrigin()
    {
        var frame = new PocPreviewFrame(PreviewRig.Config(), DashboardAddressRig.With("https://env.example.internal"));

        frame.AncestorsFor("http://localhost:3000").Should().Be("http://localhost:3000");
        frame.AncestorsFor(null).Should().Be("https://env.example.internal");
    }

    [Fact]
    public void Frame_TheDashboardUrl_ThenTheRequestOrigin_ThenNobody()
    {
        new PocPreviewFrame(PreviewRig.Config(c => c.Dialogue.DashboardUrl = "https://codeably.example.internal/runs"), DashboardAddressRig.None)
            .AncestorsFor("https://other.example.internal").Should().Be("https://codeably.example.internal");
        var unset = new PocPreviewFrame(PreviewRig.Config(), DashboardAddressRig.None);
        unset.AncestorsFor("https://dash.example.internal:8443").Should().Be("https://dash.example.internal:8443");
        unset.AncestorsFor(null).Should().Be(PocPreviewFrame.Nobody);
    }

    [Fact]
    public void Env_SetsDevFrameAndSyncSize_AndTheDatabaseProviderOnlyForADatabasePoc()
    {
        var target = PocsConfigTests.Sound().Targets[0];
        var env = new PocPreviewEnv().For(PreviewRig.Subject(), target, PreviewRig.Plan(), new PocPreviewConfig { SyncMaxBytes = 2_000_000 });

        env.ToDictionary(v => v.Name, v => v.Value).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["POC_DEV"] = "1", ["POC_FRAME_ANCESTORS"] = "https://dashboard.example.internal", ["POC_SYNC_MAX_BYTES"] = "2000000",
        });
    }

    [Fact]
    public void Image_ARecordedVersion_IsSplitIntoRegistryAndRepository_AnUnrecordedOneIsRefused()
    {
        var image = new PocPreviewImage(PreviewRig.DevImages());

        image.Of(PreviewRig.Version).Should().Be(("ghcr.io", "codeably-ai/poc-template-dev", PreviewRig.DevDigest, (string?)null));
        image.Of("0.0.1").Refusal.Should().Contain("no dev image is recorded for template version 0.0.1");
        PreviewRig.Plan().Image.Should().Be($"ghcr.io/codeably-ai/poc-template-dev@{PreviewRig.DevDigest}");
        (PreviewRig.Plan().Wakes, PreviewRig.Plan(0).Wakes).Should().Be((true, false));
    }

    private static Dictionary<string, string> Read(byte[] body)
    {
        using var reader = new TarReader(new MemoryStream(body));
        var entries = new Dictionary<string, string>();
        while (reader.GetNextEntry() is { } entry)
        {
            using var content = new StreamReader(entry.DataStream!);
            entries[entry.Name] = content.ReadToEnd();
        }
        return entries;
    }
}

internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
