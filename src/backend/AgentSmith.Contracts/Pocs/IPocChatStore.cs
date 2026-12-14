namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3f: what a PoC conversation's run reads and writes of the conversations of PoCs — the PoC a
/// conversation builds, binding a shaped PoC to it, and the conversations a removed PoC closes.</summary>
public interface IPocChatStore
{
    /// <summary>The PoC <paramref name="conversationId"/> builds, or null while it has shaped none.</summary>
    Task<long?> PocOfAsync(string conversationId, CancellationToken ct);

    /// <summary>Binds a PoC chat to the PoC it shaped; false when it builds one already.</summary>
    Task<bool> BindAsync(string conversationId, long pocId, CancellationToken ct);

    /// <summary>Every conversation of <paramref name="pocId"/>, open or closed.</summary>
    Task<IReadOnlyList<string>> ConversationsAsync(long pocId, CancellationToken ct);

    /// <summary>Closes every open conversation of <paramref name="pocId"/>; their transcripts stay.</summary>
    Task CloseAsync(long pocId, CancellationToken ct);

    /// <summary>2026-12-14-666cm: deletes the uploads (images and file sets) of <paramref name="conversationIds"/>; the
    /// number of files deleted.</summary>
    Task<int> DeleteUploadsAsync(IReadOnlyCollection<string> conversationIds, CancellationToken ct);

    /// <summary>2026-12-14-666cm: closes <paramref name="conversationId"/> while it is an open PoC chat with no PoC; false
    /// when it is not one (any more).</summary>
    Task<bool> CloseUnshapedAsync(string conversationId, CancellationToken ct);

    /// <summary>Of <paramref name="conversationIds"/>, those bound to a PoC whose preview was active at or after
    /// <paramref name="sinceTicks"/>: their build sandboxes are held.</summary>
    Task<IReadOnlyList<string>> PreviewActiveAsync(IReadOnlyCollection<string> conversationIds, long sinceTicks, CancellationToken ct);
}
