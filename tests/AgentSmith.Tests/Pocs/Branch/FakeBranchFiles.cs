using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-07-77d3c: a branch reader answering a fixed read and recording what it was asked.</summary>
internal sealed class FakeBranchFiles : IPocBranchFiles
{
    public PocBranchRead Answer { get; set; } = PocBranchRead.Failed("no branch revision in this test");

    public List<(string Kind, PocBranchRevision Revision)> Asked { get; } = [];

    public Task<PocBranchRead> AdmitAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct)
    {
        Asked.Add(("admit", revision));
        return Task.FromResult(Answer);
    }

    public Task<PocBranchRead> ReadAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct)
    {
        Asked.Add(("read", revision));
        return Task.FromResult(Answer);
    }

    public Task<PocBranchRead> HeadAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct)
    {
        Asked.Add(("head", revision));
        return Task.FromResult(Answer);
    }
}
