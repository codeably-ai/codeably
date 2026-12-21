namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>2026-12-20-7534a: a PoC's sign-in, beside the rest of <see cref="Poc"/>.</summary>
public sealed partial class Poc
{
    /// <summary>Who its guard lets in (PocSignInModes): named for a new PoC; a PoC created before the column existed reads
    /// tenant (the column's default). Changed by its makers, to or from public by pocs.admin only.</summary>
    public string SignInMode { get; set; } = AgentSmith.Contracts.Pocs.PocSignInModes.Default;

    /// <summary>2026-12-21-0b32: whether its guard was rendered and seen (PocGuardStates); none until a GitOps commit renders
    /// it.</summary>
    public string GuardState { get; set; } = AgentSmith.Contracts.Pocs.PocGuardStates.None;
}
