using AgentSmith.Server.Services.Startup;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Auth;

/// <summary>
/// 2026-12-14-666cj: the findings endpoint answers at once, before the first probe pass has run, so a test that asserts
/// on what the pass records waits for the pass first, as the dashboard's next read would.
/// </summary>
public static class FirstPassFindings
{
    public static async Task<string> ReadAsync(BootedServer server, string url = "/api/config/findings")
    {
        await server.Services.GetRequiredService<StartupProbePass>().WaitAsync(StartupProbePass.ReadBudget, CancellationToken.None);
        return await server.Client.GetStringAsync(url);
    }
}
