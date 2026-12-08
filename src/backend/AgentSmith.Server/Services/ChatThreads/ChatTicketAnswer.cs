namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-08-db59: what <see cref="ChatTicketCheck"/> found for a chat open naming a ticket.</summary>
internal enum ChatTicketAnswer
{
    Exists,
    Missing,
    /// <summary>The person holds no dialog.write in the project; the tracker was not asked.</summary>
    NoAccess,
}
