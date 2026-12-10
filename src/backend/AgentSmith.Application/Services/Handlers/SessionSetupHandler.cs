using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// Authenticates configured personas before triage. Stores bearer tokens
/// in PipelineContext and sets ActiveMode=true when at least one persona
/// successfully authenticates.
/// 2026-12-10-0e50c: a persona the operator handed a token for (--persona-token) needs no sign-in and joins as it is;
/// the signed-in personas go to ContextKeys.PersonaSessions, the key the probes read — ContextKeys.Personas keeps the
/// credentials it was given instead of being overwritten with tokens of another type.
/// </summary>
public sealed class SessionSetupHandler(
    ISessionProvider sessionProvider,
    ILogger<SessionSetupHandler> logger)
    : ICommandHandler<SessionSetupContext>
{
    public async Task<CommandResult> ExecuteAsync(
        SessionSetupContext context, CancellationToken cancellationToken)
    {
        var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (context.Pipeline.TryGet<Dictionary<string, string>>(ContextKeys.PersonaTokens, out var handed) && handed is not null)
            foreach (var (name, token) in handed) tokens[name] = token;

        if (!context.Pipeline.TryGet<Dictionary<string, PersonaCredentials>>(
                ContextKeys.Personas, out var credentials) || credentials is null || credentials.Count == 0)
        {
            if (tokens.Count > 0) return Activate(context, tokens, []);
            logger.LogInformation("No personas configured — running in passive mode");
            context.Pipeline.Set(ContextKeys.ActiveMode, false);
            return CommandResult.Ok("Passive mode — no credentials configured");
        }

        context.Pipeline.TryGet<SwaggerSpec>(ContextKeys.SwaggerSpec, out var spec);
        context.Pipeline.TryGet<string>(ContextKeys.ApiTarget, out var target);

        if (spec is null || string.IsNullOrWhiteSpace(target))
        {
            if (tokens.Count > 0) return Activate(context, tokens, [.. credentials.Keys]);
            logger.LogWarning("Swagger spec or API target missing — falling back to passive mode");
            context.Pipeline.Set(ContextKeys.ActiveMode, false);
            return CommandResult.Ok("Passive mode — swagger spec or target missing");
        }

        var failedPersonas = new List<string>();

        foreach (var (personaName, creds) in credentials)
        {
            try
            {
                var token = await sessionProvider.AuthenticateAsync(
                    target, spec, creds, cancellationToken);

                if (token is not null)
                {
                    tokens[personaName] = token;
                    logger.LogInformation("Persona '{Persona}' authenticated successfully", personaName);
                }
                else
                {
                    failedPersonas.Add(personaName);
                    logger.LogWarning("Persona '{Persona}' authentication returned null token", personaName);
                }
            }
            catch (Exception ex)
            {
                failedPersonas.Add(personaName);
                logger.LogWarning(ex, "Persona '{Persona}' authentication failed", personaName);
            }
        }

        return Activate(context, tokens, failedPersonas);
    }

    private CommandResult Activate(SessionSetupContext context, Dictionary<string, string> tokens, List<string> failedPersonas)
    {
        var activeMode = tokens.Count > 0;
        context.Pipeline.Set(ContextKeys.ActiveMode, activeMode);
        context.Pipeline.Set(ContextKeys.PersonaSessions, tokens);

        var mode = activeMode
            ? $"Active mode — {tokens.Count} persona(s) authenticated"
            : "Passive mode — no personas authenticated";

        if (failedPersonas.Count > 0)
            mode += $" (failed: {string.Join(", ", failedPersonas)})";

        logger.LogInformation("{Mode}", mode);
        return CommandResult.Ok(mode);
    }
}
