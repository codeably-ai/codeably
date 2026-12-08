namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-07-77d3f: the steps a PoC conversation's turn runs around its master (poc-build).</summary>
public static partial class CommandNames
{
    /// <summary>Puts the PoC's folder at its branch head into the conversation's build sandbox when it holds none, records
    /// what it holds, and touches and wakes the preview.</summary>
    public const string PocBuildCheckout = "PocBuildCheckoutCommand";

    /// <summary>Writes what the master changed to the PoC's branch and pushes it into the preview.</summary>
    public const string PocBuildPublishChanges = "PocBuildPublishChangesCommand";
}
