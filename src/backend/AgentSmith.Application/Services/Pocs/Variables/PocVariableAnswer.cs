using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Variables;

/// <summary>
/// 2026-12-14-666cd: the ONE rule a question asking for a PoC variable (request_variable) is answered by — SecretAnswer's
/// shape over the PoC's store. Its only answer is the fixed text "&lt;NAME&gt; is set as a PoC secret|variable of &lt;poc&gt; (by
/// &lt;person&gt;)", and only once the PoC holds NAME, readable and set after the question was asked. A value stored before
/// does not answer, and whatever a person typed (a pasted value included) never becomes the answer.
/// </summary>
public sealed class PocVariableAnswer(IPocVariableStates states, IPocVariableStore store)
{
    /// <summary>The fixed answer; null while the PoC holds no readable value under the name set after the ask.</summary>
    public async Task<string?> FixedTextAsync(long pocId, DialogPocVariable variable, DateTimeOffset askedAt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(variable);
        var state = (await states.ReadAsync(pocId, ct)).FirstOrDefault(s => string.Equals(s.Name, variable.Name, StringComparison.Ordinal));
        if (state is not { Readable: true } || state.SetAt < askedAt) return null;
        var poc = (await store.ReadAsync(pocId, ct))?.Name ?? pocId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return $"{variable.Name} is set as a PoC {(state.Secret ? "secret" : "variable")} of {poc} (by {state.SetBy}).";
    }

    /// <summary>Why a question asking for <paramref name="variable"/> cannot be answered now; null for any other question or
    /// once the PoC holds the value.</summary>
    public async Task<string?> RefusalAsync(long pocId, DialogPocVariable? variable, DateTimeOffset askedAt, CancellationToken ct) =>
        variable is not null && await FixedTextAsync(pocId, variable, askedAt, ct) is null ? NotYet(variable) : null;

    /// <summary>What a person reads when the value is not stored yet: where to store it.</summary>
    public static string NotYet(DialogPocVariable variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return $"{variable.Name} is not stored for this question yet: store it on the question card or under Variables and secrets "
            + $"(it is kept as a PoC {(variable.Secret ? "secret" : "variable")}); a value typed as an answer is never stored or passed on.";
    }
}
