namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the A2A methods whose capability the card does not declare, each answered with the error A2A names
/// for it (§3.3.4): streaming and subscription UnsupportedOperation, push configuration PushNotificationNotSupported,
/// and the extended card UnsupportedOperation, as the card offers none.
/// </summary>
internal static class A2aUnsupportedMethods
{
    public static A2aRpcException? Of(string method) => method switch
    {
        "SendStreamingMessage" or "SubscribeToTask" =>
            A2aErrors.Unsupported($"{method} is not offered: this agent does not stream (its card declares streaming false). "
                + "Use SendMessage and GetTask."),
        "CreateTaskPushNotificationConfig" or "GetTaskPushNotificationConfig" or "ListTaskPushNotificationConfigs"
            or "DeleteTaskPushNotificationConfig" => A2aErrors.PushNotifications(),
        "GetExtendedAgentCard" =>
            A2aErrors.Unsupported("This agent has no extended card; its public card at /.well-known/agent-card.json is all of it."),
        _ => null,
    };
}
