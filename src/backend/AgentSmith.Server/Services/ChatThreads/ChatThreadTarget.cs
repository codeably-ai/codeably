using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-06-d153b: the thread a dialog's output goes to, and whether this lookup bound its conversation —
/// the moment the thread is first told where the conversation lives on the dashboard.</summary>
internal sealed record ChatThreadTarget(ChatThreadLink Link, bool JustBound);
