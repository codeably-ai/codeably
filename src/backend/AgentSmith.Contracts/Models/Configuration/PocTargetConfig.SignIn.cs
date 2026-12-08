namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-12-07-77d3f: whether a sign-in proxy stands in front of the target's PoCs.</summary>
public sealed partial class PocTargetConfig
{
    /// <summary>True when a proxy in front of this target's PoCs strips the user headers from every request and sets them
    /// for the signed-in person (pocs.targets[].sign_in_proxy). Only then may a PoC trust them, so only then does a PoC
    /// conversation offer company sign-in.</summary>
    public bool SignInProxy { get; set; }
}
