using System.Net;
using System.Text;
using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Services.Delegated;
using AgentSmith.Infrastructure.Services.Providers.Source;
using AgentSmith.Server.Services.Connections.Mail;
using AgentSmith.Tests.DataAccess.Delegated;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.DataAccess.Mail;

/// <summary>
/// 2026-12-21-09b1a: a technical mail connection over the delegated rig's migrated SQLite copy, with Entra's token endpoint
/// and Graph behind one stub — the token's roles, the mailbox's answer and the probe's answer chosen per test. The app token,
/// the reads, the Test and the stored Tests as the server composes them. Nothing reaches a real tenant.
/// </summary>
internal sealed class TechnicalMailRig : IDisposable
{
    public const string MessageId = "AAMkAGI2-message-id";

    private readonly DelegatedRig _rig = new();

    public TechnicalMailRig() => _rig.Entra.Answer = Answer;

    public McpServerEntity Connection { get; set; } = DelegatedRig.MailConnection("support@example.test") with
    {
        Mode = ConnectionModes.Technical, ClientId = "mail-reader", ProbeMailbox = "ceo@example.test",
    };

    public string[] Roles { get; set; } = [];

    /// <summary>Review fix 2026-12-21: the roles of a token on Exchange Online's own resource; null (the default) is Entra
    /// refusing that token, as it does for an app with no permission there.</summary>
    public string[]? ExchangeRoles { get; set; }

    public HttpStatusCode Mailbox { get; set; } = HttpStatusCode.OK;

    public HttpStatusCode Probe { get; set; } = HttpStatusCode.Forbidden;

    public string ProbeCode { get; set; } = MailScopeTest.AccessDenied;

    public StubHttp Http => _rig.Entra;

    public DataLayerDoubles Data { get; } = new();

    public DelegatedRig Delegated => _rig;

    public MailScopeFingerprint Fingerprints => new(new DelegatedConnectionCheck(_rig.Auth));

    public DbConnectionScopeTests Stored() => new(_rig.Scopes);

    public MailAppTokens Tokens() => new(new DelegatedConnectionCheck(_rig.Auth), _rig.SecretValues.Object,
        new EntraPrincipalTokens(new HttpClient(_rig.Entra), _rig.Clock), Stored(), Fingerprints, NullLogger<MailAppTokens>.Instance);

    public MailScopeTest Test(AgentSmith.Contracts.Data.IConnectionScopeTests? scopes = null) => new(Tokens(),
        new MailScopeRead(new GraphMailClient(new HttpClient(_rig.Entra), NullLogger<GraphMailClient>.Instance), Data.Recorder(),
            new DataLayerConfigSource(), NullLogger<MailScopeRead>.Instance),
        scopes ?? Stored(), Fingerprints, _rig.Clock, NullLogger<MailScopeTest>.Instance);

    public static string Jwt(params string[] roles)
    {
        var payload = $"{{\"roles\":[{string.Join(",", roles.Select(r => $"\"{r}\""))}]}}";
        return $"h.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.s";
    }

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var url = Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri);
        if (url.StartsWith("https://login.microsoftonline.com/", StringComparison.Ordinal))
            return Token(_rig.Entra.Requests[^1].Body.Contains("outlook.office365.com", StringComparison.Ordinal) ? ExchangeRoles : Roles);
        return url.Contains("/users/support@example.test/", StringComparison.Ordinal) ? Graph(Mailbox, MailScopeTest.AccessDenied) : Graph(Probe, ProbeCode);
    }

    private static HttpResponseMessage Token(string[]? roles) => roles is null
        ? StubHttp.Json("{\"error\":\"invalid_scope\",\"error_description\":\"AADSTS1002012: The provided value for scope is not valid.\"}", HttpStatusCode.BadRequest)
        : StubHttp.Json($"{{\"access_token\":\"{Jwt(roles)}\",\"expires_in\":3600}}");

    private static HttpResponseMessage Graph(HttpStatusCode status, string code) => status == HttpStatusCode.OK
        ? StubHttp.Json($"{{\"value\":[{{\"id\":\"{MessageId}\"}}]}}")
        : StubHttp.Json($"{{\"error\":{{\"code\":\"{code}\",\"message\":\"Access is denied.\"}}}}", status);

    public void Dispose() => _rig.Dispose();
}
