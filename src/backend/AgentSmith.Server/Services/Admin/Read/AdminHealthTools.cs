using System.ComponentModel;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Events;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-17-f3a8b: the server's health as this replica sees it — its startup and configuration findings and the
/// recent system events. The server keeps no log buffer; the events are what it holds.
/// <para>2026-11-29-c7c2d: the health is a value the tool renders and GET /api/admin/health answers.</para>
/// <para>
/// 2026-12-06-11a8: the events are a page, as the other admin reads are — newest first, at most
/// dialogue.admin_read_limit, narrowed by type and continued before an instant. The whole ring was 10,000 events
/// (2.2 MB) on a polling installation, which no reader could take in.
/// </para>
/// </summary>
public sealed class AdminHealthTools(IStartupFindings findings, AdminReadSettings settings, JobsBroadcaster? broadcaster = null)
{
    [Description("Reads this server replica's health: the startup and configuration findings (subsystem, severity, "
        + "reason, project, field) and a page of its recent system events, newest first. Narrow the events by type "
        + "(e.g. TicketSkipped, PollCycleFinished); pass nextBefore as before for older ones.")]
    public string ReadHealth(string? type = null, DateTimeOffset? before = null, int? limit = null) =>
        AdminToolJson.Render(Read(type, before, limit));

    /// <summary>The answering replica, its findings and a page of its recent system events.</summary>
    public object Read(string? type = null, DateTimeOffset? before = null, int? limit = null)
    {
        var page = Page(broadcaster?.SystemRecent ?? [], type, before, settings.Rows(limit));
        return new
        {
            Replica = Environment.MachineName,
            Findings = findings.All,
            RecentSystemEvents = page.Events.Select(e => (object)e),
            SystemEventsHeld = page.Held,
            page.NextBefore,
            ServerLog = "not kept in memory — read the server's log where it runs",
        };
    }

    /// <summary>
    /// The newest <paramref name="rows"/> events of <paramref name="type"/> older than <paramref name="before"/>; the
    /// next page starts before the oldest one shown, and there is none once the held events are exhausted.
    /// </summary>
    public static HealthEventPage Page(IReadOnlyList<SystemEvent> held, string? type, DateTimeOffset? before, int rows)
    {
        var matching = held
            .Where(e => string.IsNullOrWhiteSpace(type) || string.Equals(e.Type.ToString(), type, StringComparison.OrdinalIgnoreCase))
            .Where(e => before is null || e.Timestamp < before)
            .OrderByDescending(e => e.Timestamp)
            .ToList();
        var shown = matching.Take(rows).ToList();
        return new HealthEventPage(shown, held.Count, matching.Count > shown.Count ? shown[^1].Timestamp : null);
    }
}

/// <summary>2026-12-06-11a8: one page of a replica's system events, how many it holds, and where the next page starts.</summary>
public sealed record HealthEventPage(IReadOnlyList<SystemEvent> Events, int Held, DateTimeOffset? NextBefore);
