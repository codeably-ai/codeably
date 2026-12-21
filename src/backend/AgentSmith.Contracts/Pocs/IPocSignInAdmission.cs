namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-20-7534a: whether a PoC lets a signed-in person in — asked by the sign-in code route for every sign-in, and by the
/// data layer (2026-12-20-7534c) on every app call. The answer is null when the person is admitted, otherwise the sentence
/// why not. 2026-12-20-7534e widens it with the PoC's audience.
/// </summary>
public interface IPocSignInAdmission
{
    Task<string?> RefusalAsync(PocSignInViewer viewer, CancellationToken ct);
}
