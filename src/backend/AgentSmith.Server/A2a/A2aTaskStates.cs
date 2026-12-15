namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the TaskState and Role values this host writes, spelled as the proto names them (ProtoJSON). A
/// Work it out conversation never completes, so COMPLETED, FAILED, REJECTED and AUTH_REQUIRED are only accepted as
/// a ListTasks filter.
/// </summary>
internal static class A2aTaskStates
{
    public const string Submitted = "TASK_STATE_SUBMITTED";
    public const string Working = "TASK_STATE_WORKING";
    public const string InputRequired = "TASK_STATE_INPUT_REQUIRED";
    public const string Canceled = "TASK_STATE_CANCELED";

    public const string RoleUser = "ROLE_USER";
    public const string RoleAgent = "ROLE_AGENT";

    /// <summary>Every state a ListTasks status filter may name.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Submitted, Working, "TASK_STATE_COMPLETED", "TASK_STATE_FAILED", Canceled, InputRequired,
        "TASK_STATE_REJECTED", "TASK_STATE_AUTH_REQUIRED",
    ];
}
