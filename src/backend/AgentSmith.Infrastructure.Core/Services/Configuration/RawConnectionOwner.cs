namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>2026-12-20-7534b: a connection's <c>owner:</c> block — the person's principal and name.</summary>
public sealed class RawConnectionOwner
{
    public string Principal { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
