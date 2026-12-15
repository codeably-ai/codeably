namespace AgentSmith.Server.Services.Delivery;

/// <summary>2026-12-14-666cf: the PoC a run belongs to, and the person its PoC records say started it; null when none.</summary>
public sealed record DeliveryPocRun(long PocId, string? Person);
