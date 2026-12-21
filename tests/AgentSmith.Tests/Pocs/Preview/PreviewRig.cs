using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>2026-12-07-77d3e: the pieces a preview test starts from — a PoC row, a store that remembers what was recorded,
/// a dev-image record with one digest, and the configuration source over <see cref="PocsConfigTests.Sound"/>.</summary>
internal static class PreviewRig
{
    public const string Version = "1.4.0";
    public const string DevDigest = "sha256:" + "77d3e00000000000000000000000000000000000000000000000000000000000";

    public static PocPreviewSubject Subject(string? state = null, string name = "shop", string address = "shop") =>
        new(new PreviewId(70), 7, name, address, "main", $"poc/main/{name}", $"pocs/{name}", null, state, null, null);

    /// <summary>2026-12-20-7534j: a ticket branch preview of project web, ticket 42, read from its repo 'web-src' at the root.</summary>
    public static PocPreviewSubject Branch(string? state = null, string key = "web-42") =>
        new(new PreviewId(71), null, key, key, "main", "codeably/42", string.Empty, PocDatabaseKinds.None, state, null, null)
        {
            Project = "web", Repo = "web-src",
        };

    public static PocTemplateDevImages DevImages() =>
        PocTemplateDevImages.Given("ghcr.io/codeably-ai/poc-template-dev", new Dictionary<string, string> { [Version] = DevDigest });

    public static PocPreviewPlan Plan(int replicas = 1, string? head = "abc123") =>
        new("poc-shop-preview", "shop-preview.poc.example.internal", "ghcr.io", "codeably-ai/poc-template-dev", DevDigest, replicas,
            Version, head, "https://dashboard.example.internal");

    public static PocsConfigSource Config(Action<AgentSmithConfig>? change = null)
    {
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };
        change?.Invoke(config);
        return new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
    }
}

/// <summary>2026-12-07-77d3e: an in-memory preview store over one subject, recording every state written.</summary>
internal sealed class FakePreviewStore(PocPreviewSubject? subject = null) : IPocPreviewStore
{
    public PocPreviewSubject? Subject { get; set; } = subject;

    public string? Holder { get; set; }

    /// <summary>2026-12-20-7534j: who KeyHolderAsync answers.</summary>
    public string? KeyHolder { get; set; }

    /// <summary>2026-12-20-7534j: the rows every PreviewId-keyed write went to.</summary>
    public List<PreviewId> Written { get; } = [];

    public List<string> Recorded { get; } = [];

    public int Touched { get; private set; }

    public int Forgotten { get; private set; }

    public Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) => Task.FromResult(Subject);

    public Task<PocPreviewSubject?> ReadAsync(PreviewId previewId, CancellationToken ct) => Task.FromResult(Subject);

    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) => Task.FromResult(Holder);

    public Task<string?> KeyHolderAsync(string target, string name, string address, PreviewId self, CancellationToken ct) => Task.FromResult(KeyHolder);

    public Task RecordAsync(PreviewId previewId, string state, string? templateVersion, CancellationToken ct)
    {
        Written.Add(previewId);
        return RecordAsync(previewId.Value, state, templateVersion, ct);
    }

    public Task RecordRenderedAsync(PreviewId previewId, string rendered, CancellationToken ct) => RecordRenderedAsync(previewId.Value, rendered, ct);

    public Task TouchAsync(PreviewId previewId, CancellationToken ct) => TouchAsync(previewId.Value, ct);

    public Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct)
    {
        Recorded.Add(state);
        if (Subject is not null) Subject = Subject with { PreviewState = state, PreviewTemplateVersion = templateVersion ?? Subject.PreviewTemplateVersion };
        return Task.CompletedTask;
    }

    public List<string> Rendered { get; } = [];

    public Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct)
    {
        Rendered.Add(rendered);
        return Task.CompletedTask;
    }

    public Task TouchAsync(long pocId, CancellationToken ct)
    {
        Touched++;
        return Task.CompletedTask;
    }

    public string? PreviewRunHeldBy { get; set; }

    public List<string> ClaimedFor { get; } = [];

    public Task<string?> ClaimForRunAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct)
    {
        if (PreviewRunHeldBy is null) ClaimedFor.Add(runId);
        return Task.FromResult(PreviewRunHeldBy);
    }

    public Task ForgetAsync(long pocId, CancellationToken ct)
    {
        Forgotten++;
        return Task.CompletedTask;
    }

    /// <summary>2026-12-21-5fc2: the branch previews BranchesAsync answers, and the rows deleted.</summary>
    public List<BranchPreview> Branches { get; } = [];

    public List<PreviewId> Deleted { get; } = [];

    public Task<IReadOnlyList<BranchPreview>> BranchesAsync(string project, CancellationToken ct) => Task.FromResult<IReadOnlyList<BranchPreview>>([.. Branches]);

    public Task<string?> ClaimForRunAsync(PreviewId previewId, string runId, TimeSpan staleAfter, CancellationToken ct) =>
        ClaimForRunAsync(previewId.Value, runId, staleAfter, ct);

    public Task DeleteAsync(PreviewId previewId, CancellationToken ct)
    {
        Deleted.Add(previewId);
        return Task.CompletedTask;
    }
}
