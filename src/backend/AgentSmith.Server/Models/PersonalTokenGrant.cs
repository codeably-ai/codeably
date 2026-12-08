namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-07-8c7f: what a personal token will carry, taken from the signed-in person who asked — their subject and
/// name, the role, group and permission claim values of that bearer, the label, scope and lifetime in days. A token is
/// issued from it at once, or (a chat link) later, when the chat account finishes the link.
/// </summary>
public sealed record PersonalTokenGrant(
    string OwnerSubject,
    string OwnerName,
    string Label,
    string Scope,
    IReadOnlyList<string> RoleValues,
    IReadOnlyList<string> GroupValues,
    IReadOnlyList<string> PermissionValues,
    int Days);
