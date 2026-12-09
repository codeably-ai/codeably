namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-08-48ab: how the Teams bot's app registration is set up in Azure, which decides where its Bot Framework token
/// comes from. MultiTenant asks the botframework.com authority; SingleTenant asks the bot's own directory
/// (TEAMS_TENANT_ID). Azure creates no new multi-tenant bots after 2025-07-31; existing ones keep working.
/// </summary>
public enum TeamsAppType
{
    MultiTenant,
    SingleTenant,
}
