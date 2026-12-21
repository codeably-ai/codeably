namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>2026-12-21-09b1a: what Graph answered one read — its HTTP status and, when it refused, its error code; no body.</summary>
public sealed record GraphStatus(int Status, string? Code)
{
    public bool Answered => Status is >= 200 and < 300;
}
