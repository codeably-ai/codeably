using System.Text;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.Pocs.Commit;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>
/// 2026-12-17-5712, real git: a branch read refuses kinds and count from a sizeless listing before the checkout, checks the
/// folder out — the blob-less clone fetching its blobs in one request — and refuses sizes from a local sized listing before
/// a byte is read. Every refusal reads as it did when the sized listing came first.
/// </summary>
public sealed class PocBranchFilesTests
{
    private const string Folder = PocGitRig.Folder;
    private const long Mb = 1024L * 1024;

    [Fact]
    public async Task Read_WithinBounds_ReadsTheFolderFiles_AtTheBranchHead()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var head = await rig.PushPocBranchAsync(new Dictionary<string, string> { ["app.py"] = "print(1)\n", ["Dockerfile"] = "FROM scratch\n" });

        var read = await rig.BranchFiles(await rig.PromisorRepoAsync()).HeadAsync(Revision(), new PocArchiveLimits(), default);

        (read.Refusal, read.Failure, read.CommitSha).Should().Be((null, null, head));
        read.Files.Select(f => (f.Path, Encoding.UTF8.GetString(f.Content))).Should()
            .BeEquivalentTo([("app.py", "print(1)\n"), ("Dockerfile", "FROM scratch\n")]);
    }

    [Fact]
    public async Task Read_ALink_RefusedAsKinds()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var head = await rig.PushPocBranchAsync(new Dictionary<string, string> { ["app.py"] = "print(1)\n" }, link: "odd");

        var read = await rig.BranchFiles(await rig.PromisorRepoAsync()).HeadAsync(Revision(), new PocArchiveLimits(), default);

        read.CommitSha.Should().Be(head);
        (read.Refusal!.Check, read.Refusal.Reason).Should().Be((PocArchiveChecks.Kinds,
            $"'{Folder}/odd' is a symbolic link, not a regular file; a PoC's source holds files and folders only, because a link can reach outside it."));
    }

    [Fact]
    public async Task Read_TooManyFiles_RefusedBeforeTheCheckout()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        await rig.PushPocBranchAsync(new Dictionary<string, string> { ["a"] = "a", ["b"] = "b", ["c"] = "c" });
        var steps = Recording(rig);

        var read = await rig.BranchFiles(await rig.PromisorRepoAsync()).HeadAsync(Revision(), new PocArchiveLimits { MaxEntries = 2 }, default);

        (read.Refusal!.Check, read.Refusal.Reason).Should().Be((PocArchiveChecks.Bounds,
            $"the folder holds 3 files, more than 2 ({PocArchiveLimits.MaxEntriesKey})"));
        steps.Should().NotContain(s => s.Args!.Contains("checkout"));
    }

    [Fact]
    public async Task Read_FileOverBound_RefusedBeforeBytesAreRead()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        await rig.PushPocBranchAsync(new Dictionary<string, string> { ["big"] = new string('x', (int)(Mb + Mb / 2)), ["app.py"] = "print(1)\n" });
        var steps = Recording(rig);

        var read = await rig.BranchFiles(await rig.PromisorRepoAsync()).HeadAsync(Revision(), new PocArchiveLimits { MaxFileMb = 1 }, default);

        (read.Refusal!.Check, read.Refusal.Reason).Should().Be((PocArchiveChecks.Bounds,
            $"'{Folder}/big' is {Mb + Mb / 2} bytes, more than 1 MB ({PocArchiveLimits.MaxFileMbKey})"));
        steps.Should().OnlyContain(s => s.Command == "git");
    }

    [Fact]
    public async Task Read_FolderOverTotal_RefusedAsBounds()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        await rig.PushPocBranchAsync(new Dictionary<string, string> { ["x"] = new string('x', 600_000), ["y"] = new string('y', 600_000) });

        var read = await rig.BranchFiles(await rig.PromisorRepoAsync()).HeadAsync(Revision(), new PocArchiveLimits { MaxUnpackedMb = 1 }, default);

        (read.Refusal!.Check, read.Refusal.Reason).Should().Be((PocArchiveChecks.Bounds,
            $"the folder holds 1200000 bytes, more than 1 MB ({PocArchiveLimits.MaxUnpackedMbKey})"));
    }

    // Sizing a blob in a blob-less clone fetches it alone (92.8 s for 83 files over SSH); the checkout fetches them together.
    [Fact]
    public async Task Checkout_FetchesBlobsInOneRequest()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        await rig.PushPocBranchAsync(Enumerable.Range(0, 6).ToDictionary(i => $"f{i}.txt", i => $"file {i}\n"));
        var trace = Path.Combine(Path.GetTempPath(), "as-5712-trace-" + Guid.NewGuid().ToString("N"));
        rig.Wrap = s => new GitTracingSandbox(s, trace);

        try
        {
            var read = await rig.BranchFiles(await rig.PromisorRepoAsync()).HeadAsync(Revision(), new PocArchiveLimits(), default);

            read.Files.Should().HaveCount(6);
            (await rig.GitAsync(rig.Sandboxes[^1], "config", "--get", "remote.origin.promisor")).Should().Be("true", "a full clone fetches nothing");
            GitTracingSandbox.FetchesStarted(trace).Should().Be(1);
        }
        finally
        {
            File.Delete(trace);
        }
    }

    private static PocBranchRevision Revision() => new("main", PocGitRig.Branch, Folder, null, null);

    private static List<Step> Recording(PocGitRig rig)
    {
        var steps = new List<Step>();
        rig.Wrap = s => new FaultingSandbox(s, step => { steps.Add(step); return null; });
        return steps;
    }
}
