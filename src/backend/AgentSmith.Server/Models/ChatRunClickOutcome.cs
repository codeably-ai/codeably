namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153e: what became of a button click in a chat thread, as far as run questions go.</summary>
public enum ChatRunClickOutcome
{
    /// <summary>The button belongs to no run question; the caller handles it.</summary>
    NotRunQuestion,

    /// <summary>The run question was answered as the person who clicked.</summary>
    Answered,

    /// <summary>The click answered nothing, and the thread was told why.</summary>
    Declined,
}
