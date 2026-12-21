namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>2026-12-20-7534b: a connection's <c>frame:</c> block — persons only.</summary>
public sealed class RawConnectionFrame
{
    public int? MaxPeople { get; set; }
    public string? Note { get; set; }
}
