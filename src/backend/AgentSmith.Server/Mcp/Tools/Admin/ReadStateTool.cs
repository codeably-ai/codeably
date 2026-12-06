namespace AgentSmith.Server.Mcp.Tools.Admin;

/// <summary>
/// 2026-11-29-c7c2e: the installation's state — the run list, leases, the capacity queue, this replica's health, the
/// admin holds, the configuration, its settings and the secret names — one aspect per route.
/// </summary>
internal sealed class ReadStateTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_state",
        "Reads the installation's state: runs, active run leases, the capacity queue, health of the replica that answers, "
        + "admin holds, the configuration, its settings types and one settings document, and the secret names (no values).",
        "aspect",
        [
            McpToolParameters.Aspect,
            new("project", McpParameterType.String, "runs: of this project."),
            new("status", McpParameterType.String, "runs: with this status."),
            new("before_id", McpParameterType.String, "runs: older than this run id."),
            new("before", McpParameterType.String, "health: older than nextBefore."),
            McpToolParameters.Limit,
            new("type", McpParameterType.String, "settings: a settings type; health: an event type."),
        ],
        [
            McpBinding.Get("runs", "/api/admin/runs", McpArgument.Query("project"), McpArgument.Query("status"),
                McpArgument.Query("before_id"), McpArgument.Query("limit")),
            McpBinding.Get("active_runs", "/api/admin/active-runs"),
            McpBinding.Get("capacity_queue", "/api/admin/capacity-queue"),
            McpBinding.Get("health", "/api/admin/health", McpArgument.Query("type"), McpArgument.Query("before"),
                McpArgument.Query("limit")), // 2026-12-06-11a8: a page of events, not the whole ring
            McpBinding.Get("admin_holds", "/api/holds/admin"),
            McpBinding.Get("config", "/api/config"),
            McpBinding.Get("settings_types", "/api/config/settings"),
            McpBinding.Get("settings", "/api/config/settings/{type}", McpArgument.Path("type")),
            McpBinding.Get("secret_names", "/api/config/secret-values"),
        ]);
}
