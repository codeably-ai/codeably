namespace AgentSmith.Contracts.Commands;

/// <summary>2026-11-23-933db: the steps of the PoC runs.</summary>
public static partial class CommandNames
{
    /// <summary>Checks a PoC's uploaded archive in process and records its revision validated or refused.</summary>
    public const string PocIntake = "PocIntakeCommand";

    /// <summary>2026-11-23-933dc: scans a validated PoC revision for secrets and dependency vulnerabilities and blocks it
    /// before anything is committed.</summary>
    public const string PocCodeScan = "PocCodeScanCommand";

    /// <summary>2026-11-23-933dc: commits a passed PoC revision into its folder of the target's source repo.</summary>
    public const string PocSourceCommit = "PocSourceCommitCommand";

    /// <summary>2026-11-23-933dd: has the source repo host's pipeline build, image-scan and push a committed revision, and
    /// reads back its state, scan report and pushed digest.</summary>
    public const string PocPipelineBuild = "PocPipelineBuildCommand";

    /// <summary>2026-11-23-933dd: writes the PoC build pipeline's definition into a target's source repo, once.</summary>
    public const string PocTargetInstall = "PocTargetInstallCommand";

    /// <summary>2026-11-23-933dg: writes a PoC's variables — secrets into the store under the PoC's scope, plain values on
    /// the Poc row — for the person the endpoint let write them.</summary>
    public const string WritePocVariables = "WritePocVariablesCommand";

    /// <summary>2026-11-23-933dg: seals a PoC's secret variables to the target's certificate for the
    /// GitOps commit.</summary>
    public const string SealPocVariables = "SealPocVariablesCommand";

    /// <summary>2026-12-07-77d3b: ensures the schema and login of a PoC that keeps data in its target's database and writes
    /// DB_URL, DB_SCHEMA and DB_PROVIDER as its variables for the seal.</summary>
    public const string EnsurePocDatabase = "EnsurePocDatabaseCommand";

    /// <summary>2026-12-20-7534a: mints a PoC's POC_GUARD_KEY once and refuses a signed-in PoC on an installation that names
    /// no auth.authority or dialogue.dashboard_url.</summary>
    public const string EnsurePocSignIn = "EnsurePocSignInCommand";

    /// <summary>2026-12-20-7534e: refuses a deploy whose audience is outside its technical connections' frames or whose
    /// privacy notice is unconfirmed or confirmed for less than it discloses.</summary>
    public const string PocAudienceGate = "PocAudienceGateCommand";

    /// <summary>2026-11-23-c81eb: renders a PoC's hardened manifests from the source repo's app template and the desired
    /// state, and commits them with the sealed secrets straight onto the default branch.</summary>
    public const string GitOpsCommit = "GitOpsCommitCommand";

    /// <summary>2026-11-23-c81ec: follows a PoC's rollout on Argo CD until the live Deployment carries this render and
    /// Argo reports it Synced and Healthy, or fails naming why; writes the revision's rollout state and the PoC state.</summary>
    public const string PocRolloutFollow = "PocRolloutFollowCommand";

    /// <summary>2026-12-10-0e50b: after a settled rollout, GETs the PoC's live address for exposed files and unauthenticated
    /// reach and records the notes as the revision's live scan stage — never blocks.</summary>
    public const string PocLiveCheck = "PocLiveCheckCommand";

    /// <summary>2026-11-23-c81ed: re-checks a lifecycle act's precondition against the Poc row and puts the desired state it
    /// wants (or the PoC's absence) into the run for the GitOps commit; it writes nothing.</summary>
    public const string PocAct = "PocActCommand";
}
