namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-21-0b32: one TCP connect from codeably's pod to a host and port inside the cluster, within
/// <c>timeout</c> — whether it was answered, refused or dropped, or the name did not resolve. Never throws for the
/// address's own failures.</summary>
public interface IPocServiceConnect
{
    Task<PocServiceConnectAnswer> ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken ct);
}
