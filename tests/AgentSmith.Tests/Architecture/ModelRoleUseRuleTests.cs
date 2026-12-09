using System.Text.RegularExpressions;
using AgentSmith.Contracts.Providers;
using FluentAssertions;

namespace AgentSmith.Tests.Architecture;

/// <summary>
/// 2026-12-09-d143b: every model call names its use in ModelRoleUses and takes the role from it, so the Activities tab
/// lists under each role what the code runs on it. It replaces 2026-09-25-2fa7's TaskRoleReachTests: a role with a use
/// that the code references is a role something asks for.
/// <para>
/// The ban is on the TOKEN, comments included, not on a call shape: a target-typed new or a private helper slips past a
/// call-shape regex, a token does not.
/// </para>
/// </summary>
public sealed class ModelRoleUseRuleTests
{
    /// <summary>The files that define, route or report roles rather than ask a model for one. LlmIntentParser runs on
    /// a made-up agent no operator's choice reaches, so it is no use of an agent's role.</summary>
    private static readonly string[] Allowed =
    [
        "ModelRoleUses.cs", "TaskType.cs", "ModelRoleSlots.cs", "ModelRoleChain.cs", "ChatClientFactory.cs",
        "ModelRunSlotKey.cs", "ModelRoleFindings.cs", "AgentCatalogProjection.cs", "ConfigStudioCapabilities.cs",
        "LlmIntentParser.cs",
    ];

    private static readonly Regex RoleToken = new(
        $@"\bTaskType\.({string.Join("|", Enum.GetNames<TaskType>())})\b", RegexOptions.Compiled);

    private static readonly Regex UseReference = new(@"\bModelRoleUses\.(\w+)\b", RegexOptions.Compiled);

    private static readonly Regex Comment = new(@"//[^\n]*|/\*.*?\*/", RegexOptions.Compiled | RegexOptions.Singleline);

    [Fact]
    public void NoSourceOutsideTheAllowlist_NamesARoleItself()
    {
        Sources().Where(f => !Allowed.Contains(Path.GetFileName(f)) && RoleToken.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(ArchitectureSources.BackendRoot, f))
            .Should().BeEmpty("a model call names its use in ModelRoleUses and takes the role from it");
    }

    [Fact]
    public void EveryRole_HasAUse() =>
        Enum.GetValues<TaskType>().Where(r => ModelRoleUses.Of(r).Count == 0)
            .Should().BeEmpty("a role nothing uses is a setting wired to nothing");

    [Fact]
    public void EveryUse_IsReferencedInCode_OutsideTheTable()
    {
        var referenced = Sources().Where(f => Path.GetFileName(f) != "ModelRoleUses.cs")
            .SelectMany(f => UseReference.Matches(Comment.Replace(File.ReadAllText(f), string.Empty)))
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        // MasterOf picks among the four master uses inside the table, and the master loop references MasterOf.
        string[] pickedByMasterOf = ["CodingMaster", "ScanMaster", "PocBuildTurn", "DesignTurn"];

        typeof(ModelRoleUses).GetProperties().Where(p => p.PropertyType == typeof(ModelRoleUse)).Select(p => p.Name)
            .Where(name => !referenced.Contains(name) && !(pickedByMasterOf.Contains(name) && referenced.Contains("MasterOf")))
            .Should().BeEmpty("a use listed in the UI must be what some code actually asks for");
    }

    [Fact]
    public void All_HoldsEveryDeclaredUse_WithUniqueIds()
    {
        var declared = typeof(ModelRoleUses).GetProperties().Where(p => p.PropertyType == typeof(ModelRoleUse))
            .Select(p => (ModelRoleUse)p.GetValue(null)!).ToList();

        ModelRoleUses.All.Should().BeEquivalentTo(declared);
        ModelRoleUses.All.Select(u => u.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Rule_CountsACommentedToken_AndIgnoresACommentedUse()
    {
        RoleToken.IsMatch("// see TaskType.Primary").Should().BeTrue();
        RoleToken.IsMatch("request.TaskType.ToString()").Should().BeFalse();
        UseReference.IsMatch(Comment.Replace("/// <see cref=\"ModelRoleUses.CodeMap\"/>", string.Empty)).Should().BeFalse();
    }

    private static IEnumerable<string> Sources() =>
        Directory.EnumerateFiles(ArchitectureSources.BackendRoot, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));
}
