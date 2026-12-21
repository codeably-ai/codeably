using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;

namespace AgentSmith.Application.Services.Pocs.Variables;

/// <summary>
/// 2026-11-23-933dg: the ONE rule a PoC variable write is held to, checked by the route and the import before anything
/// is written and again by the run: an environment-variable name of at most the stored name's width, a secret value as
/// long as the masker masks, a value under pocs.variables.max_value_kb, and at most pocs.variables.max_names names once
/// written. Each problem names the value, the reason and the key; none names a value. 2026-11-30-9f35a: the name rule
/// is <see cref="SecretNameRule"/>, shared with project secrets. 2026-12-07-77d3b: DB_URL, DB_SCHEMA and DB_PROVIDER
/// are refused whether set, written plain or deleted: EnsurePocDatabase owns them. 2026-12-14-666cd: so are the preview's
/// own names (<see cref="Preview.PocPreviewSecretNames.Reserved"/>) when set: the preview owns them; one stored
/// before may still be deleted. 2026-12-20-7534a: so is POC_GUARD_KEY, the guard's key, kept in a scope of its own.
/// </summary>
public sealed class PocVariableRules(SecretNameRule names)
{
    public IReadOnlyList<string> Problems(
        IReadOnlyList<PocVariableEntry> entries, IEnumerable<string> existing, PocVariablesConfig limits)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(limits);
        var problems = entries.SelectMany(entry => EntryProblems(entry, limits)).ToList();
        foreach (var twice in entries.GroupBy(e => e.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            problems.Add($"The PoC variable {twice.Key} is named {twice.Count()} times in one write; name it once.");
        var names = Resulting(entries, existing);
        if (names > limits.MaxNames)
            problems.Add($"The PoC would hold {names} variables; {PocVariablesConfig.MaxNamesKey} allows {limits.MaxNames}, "
                + $"because {PocVariablesConfig.Reason}.");
        return problems;
    }

    /// <summary>2026-12-14-666cd: the name rule alone — an environment-variable name that is not reserved; null when the name
    /// may be written. request_variable asks only for a name that passes it.</summary>
    public string? NameProblem(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (names.Problem(name, "PoC variable") is { } problem) return problem;
        if (PocDatabaseVariables.Reserved.Contains(name)) // 2026-12-07-77d3b
            return $"{name} is reserved: codeably sets it from the PoC's database schema, so it cannot be written here.";
        if (SignIn.PocGuardNames.Reserved.Contains(name)) // 2026-12-20-7534a
            return $"{name} is reserved: it is the key of the PoC's sign-in guard, which only codeably and the guard hold.";
        return Preview.PocPreviewSecretNames.Reserved.Contains(name) // 2026-12-14-666cd
            ? $"{name} is reserved: codeably sets it for the PoC's preview, so it cannot be written here."
            : null;
    }

    private IEnumerable<string> EntryProblems(PocVariableEntry entry, PocVariablesConfig limits)
    {
        if (WriteNameProblem(entry) is { } name) yield return name;
        if (entry.Kind is not (PocVariableKinds.Secret or PocVariableKinds.Plain or PocVariableKinds.Delete))
            yield return $"'{entry.Kind}' is no PoC variable kind (secret, plain, delete).";
        if (entry.Kind == PocVariableKinds.Secret && (entry.Secret?.Length ?? 0) < SecretMasker.MinimumMaskedLength)
            yield return $"The secret PoC variable {entry.Name} must be at least {SecretMasker.MinimumMaskedLength} characters: "
                + "a shorter one would not be masked in what runs record. A value that need not be secret can be plain.";
        if (entry.Kind == PocVariableKinds.Plain && entry.Plain is null)
            yield return $"The plain PoC variable {entry.Name} has no value.";
        if (entry.ValueBytes > limits.MaxValueKb * 1024L)
            yield return $"The PoC variable {entry.Name} is {(entry.ValueBytes + 1023) / 1024} KB; {PocVariablesConfig.MaxValueKbKey} "
                + $"allows {limits.MaxValueKb} KB, because {PocVariablesConfig.Reason}.";
    }

    // A preview-reserved name may be deleted: one stored before 666cd reserved it would otherwise stay for good.
    private string? WriteNameProblem(PocVariableEntry entry) =>
        entry.Kind == PocVariableKinds.Delete && Preview.PocPreviewSecretNames.Reserved.Contains(entry.Name)
            ? null
            : NameProblem(entry.Name);

    private static int Resulting(IReadOnlyList<PocVariableEntry> entries, IEnumerable<string> existing)
    {
        var names = new HashSet<string>(existing, StringComparer.Ordinal);
        foreach (var entry in entries)
            if (entry.Kind == PocVariableKinds.Delete) names.Remove(entry.Name);
            else names.Add(entry.Name);
        return names.Count;
    }
}
