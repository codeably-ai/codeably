namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>2026-12-20-7534c: raw YAML shape of one table of a database connection's slice.</summary>
public sealed class RawConnectionSliceTable
{
    public string Name { get; set; } = string.Empty;
    public List<string> Columns { get; set; } = [];
    public List<string> Masked { get; set; } = [];
}
