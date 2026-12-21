namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: a PoC's Audience panel — its sign-in mode, its viewers, the open access requests, its technical
/// connections' frames, the privacy notice, and how many hours a viewer's guard session holds (a removed viewer keeps the
/// app's own UI until it ends, while the data stops at once).
/// </summary>
internal sealed record PocAudienceView(
    string Mode, IReadOnlyList<PocViewerView> Viewers, IReadOnlyList<PocAccessRequestView> Requests,
    IReadOnlyList<PocConnectionFrameView> Connections, PocPrivacyNoticeView Notice, int SessionHours);
