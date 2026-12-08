namespace AgentSmith.Server.Services.Pocs.Publish;

/// <summary>2026-12-07-77d3c: the revision Publish wrote and the poc-publish run it queued.</summary>
internal sealed record PocPublishAnswer(long PocId, int Revision, string RunId);
