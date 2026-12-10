using System.Diagnostics;
using System.Text;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Entities;
using AgentSmith.Sandbox.Wire;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Security;

/// <summary>
/// Scans git commit history for secrets that were committed and later deleted.
/// Drives the git CLI inside the sandbox (Step{Kind=Run}) and parses the unified
/// diff output via <see cref="GitDiffSecretMatcher"/>. No LibGit2Sharp dependency.
/// </summary>
public sealed class GitHistoryScanner(
    PatternDefinitionLoader loader,
    PatternsDirectoryResolver directoryResolver,
    PatternCompiler compiler,
    GitDiffSecretMatcher matcher,
    GitHistoryLog log,
    HistorySecretWalk walk,
    ILogger<GitHistoryScanner> logger,
    TimeProvider? clock = null) : IGitHistoryScanner
{
    private const int MaxCommits = 500;
    private const string SecretsCategory = "secrets";

    public async Task<GitHistoryScanResult> ScanAsync(
        ISandbox sandbox, ISandboxFileReader reader, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();

        var secretPatterns = LoadSecretPatterns();
        if (secretPatterns.Count == 0)
        {
            logger.LogWarning("No secret patterns loaded, git history scan returns empty result");
            return new GitHistoryScanResult([], 0, (int)sw.ElapsedMilliseconds);
        }

        var rawLog = await RunGitAsync(sandbox,
            ["log", $"--max-count={MaxCommits}", "-p", "--no-color", "--unified=0", GitHistoryLog.Format],
            cancellationToken);
        if (rawLog is null)
        {
            logger.LogWarning("git log failed inside sandbox; returning empty git-history scan result");
            return new GitHistoryScanResult([], 0, (int)sw.ElapsedMilliseconds);
        }

        var headContent = await matcher.BuildHeadContentIndexAsync(
            reader, sandbox.WorkDirectory(), secretPatterns, cancellationToken);
        var commits = log.Parse(rawLog);
        // 2026-12-10-0e50d: the walk is bounded, so a secret's age is a lower bound once the bound was reached.
        var findings = walk.Walk(commits, secretPatterns, headContent, (clock ?? TimeProvider.System).GetUtcNow(),
            truncated: commits.Count >= MaxCommits);

        sw.Stop();

        logger.LogDebug(
            "Git history scan finished: {Findings} findings in {Commits} commits ({Duration}ms)",
            findings.Count, commits.Count, sw.ElapsedMilliseconds);

        return new GitHistoryScanResult(findings, commits.Count, (int)sw.ElapsedMilliseconds);
    }

    private IReadOnlyList<CompiledPattern> LoadSecretPatterns()
    {
        var dir = directoryResolver.Resolve();
        var definitions = loader.LoadFromDirectory(dir);
        var secretsOnly = definitions
            .Where(d => string.Equals(d.Category, SecretsCategory, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return compiler.Compile(secretsOnly);
    }

    private static async Task<string?> RunGitAsync(
        ISandbox sandbox, IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder();
        var step = new Step(
            SchemaVersion: Step.CurrentSchemaVersion,
            StepId: Guid.NewGuid(),
            Kind: StepKind.Run,
            Command: "git",
            Args: args,
            TimeoutSeconds: 120);
        // 2026-12-10-0e50d: reported on the calling thread. Progress<T> posted each line to the thread pool, so lines
        // were still in flight when the step returned: live runs walked 496 and 498 of 500 commits.
        var progress = new SyncProgress<StepEvent>(ev =>
        {
            if (ev.Kind == StepEventKind.Stdout) sb.AppendLine(ev.Line);
        });
        var result = await sandbox.RunStepAsync(step, progress, cancellationToken);
        return result.ExitCode == 0 ? sb.ToString() : null;
    }
}
