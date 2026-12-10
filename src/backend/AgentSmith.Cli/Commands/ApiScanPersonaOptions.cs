using System.CommandLine;
using System.CommandLine.Invocation;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Cli.Commands;

/// <summary>
/// The api-scan options that say who the scan acts as and what it may send: p79's persona credentials (admin, user1,
/// user2), 2026-12-10-0e50c's persona by token (--persona-token, no sign-in) and --allow-writes for the master's
/// api_request. Moved out of ApiScanCommand with 0e50c, the way SourceOptions holds the source flags.
/// </summary>
internal sealed class ApiScanPersonaOptions
{
    private readonly Option<string?> _adminUser = new("--admin-user", "Admin persona username");
    private readonly Option<string?> _adminPass = new("--admin-pass", "Admin persona password");
    private readonly Option<string?> _user1User = new("--user1-user", "User1 persona username");
    private readonly Option<string?> _user1Pass = new("--user1-pass", "User1 persona password");
    private readonly Option<string?> _user2User = new("--user2-user", "User2 persona username");
    private readonly Option<string?> _user2Pass = new("--user2-pass", "User2 persona password");
    private readonly Option<string[]> _personaToken = new("--persona-token",
        "Persona by bearer token: name=env:VARIABLE (preferred) or name=token; repeatable");
    private readonly Option<bool> _allowWrites = new("--allow-writes",
        "Let the scan send write methods (POST, PUT, PATCH, DELETE) to the target — for a test system only");

    public void AddTo(Command command)
    {
        foreach (var option in new Option[] { _adminUser, _adminPass, _user1User, _user1Pass, _user2User, _user2Pass, _personaToken, _allowWrites })
            command.AddOption(option);
    }

    /// <summary>Puts the personas and the write permission into the request context; returns the persona names, or
    /// the problem with a --persona-token value.</summary>
    public (IReadOnlyList<string> Personas, string? Problem) ApplyTo(InvocationContext ctx, Dictionary<string, object> contextData)
    {
        var credentials = new Dictionary<string, PersonaCredentials>(StringComparer.OrdinalIgnoreCase);
        Add(credentials, "admin", ctx.ParseResult.GetValueForOption(_adminUser), ctx.ParseResult.GetValueForOption(_adminPass));
        Add(credentials, "user1", ctx.ParseResult.GetValueForOption(_user1User), ctx.ParseResult.GetValueForOption(_user1Pass));
        Add(credentials, "user2", ctx.ParseResult.GetValueForOption(_user2User), ctx.ParseResult.GetValueForOption(_user2Pass));
        var (tokens, problem) = PersonaTokenOption.Parse(ctx.ParseResult.GetValueForOption(_personaToken), Environment.GetEnvironmentVariable);
        if (problem is not null) return ([], problem);

        if (credentials.Count > 0) contextData[ContextKeys.Personas] = credentials;
        if (tokens.Count > 0) contextData[ContextKeys.PersonaTokens] = tokens;
        if (ctx.ParseResult.GetValueForOption(_allowWrites)) contextData[ContextKeys.ApiProbeAllowWrites] = true;
        return ([.. credentials.Keys.Concat(tokens.Keys).Distinct(StringComparer.OrdinalIgnoreCase)], null);
    }

    private static void Add(Dictionary<string, PersonaCredentials> personas, string name, string? username, string? password)
    {
        if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
            personas[name] = new PersonaCredentials { Username = username, Password = password };
    }
}
