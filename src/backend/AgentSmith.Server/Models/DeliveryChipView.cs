namespace AgentSmith.Server.Models;

/// <summary>2026-12-14-666cf: one filter chip — its value and how many runs it holds under the other chips' selections.</summary>
public sealed record DeliveryChipView(string Value, int Count);
