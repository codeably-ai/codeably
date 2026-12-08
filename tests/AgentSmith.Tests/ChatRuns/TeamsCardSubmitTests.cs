using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Moq;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>
/// 2026-12-08-9ac8: a click on a Teams card's Action.Submit button arrives as a message activity with the button's data
/// in <c>value</c> and no text; the Teams endpoint hands that value to the same handler an invoke reaches.
/// </summary>
public sealed class TeamsCardSubmitTests
{
    private const string AppId = "app-1";
    private const string ProposalId = "b7c2e0d4a1f94e43";
    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "connector-key" };
    private readonly Mock<IChatThreadWindow> _window = new();
    private readonly Mock<IChatRunQuestionClicks> _runQuestions = new();
    private readonly TaskCompletionSource<ChatThreadClick> _clicked = new(TaskCreationOptions.RunContinuationsAsynchronously);

    [Fact]
    public void TeamsCardSubmit_MessageWithCardData_IsTheValue() =>
        TeamsCardSubmit.Of(JsonNode.Parse(Activity(ProposalId, "approve"))!)!["answer"]!.GetValue<string>().Should().Be("approve");

    [Theory]
    [InlineData("""{"type":"message","text":"approve"}""")]
    [InlineData("""{"type":"message","value":{"action":"refresh"}}""")]
    [InlineData("""{"type":"message","value":"approve"}""")]
    public void TeamsCardSubmit_TextOrForeignValue_IsNull(string activity) =>
        TeamsCardSubmit.Of(JsonNode.Parse(activity)!).Should().BeNull();

    [Fact]
    public async Task TeamsEndpoint_ProposalApproveClick_ReachesTheThreadsCard()
    {
        _window.Setup(w => w.TryClickAsync(It.IsAny<ChatThreadClick>(), It.IsAny<CancellationToken>()))
            .Callback((ChatThreadClick click, CancellationToken _) => _clicked.TrySetResult(click)).ReturnsAsync(true);

        var result = await PostAsync(Activity(ProposalId, "approve"));

        result.Should().BeAssignableTo<IStatusCodeHttpResult>().Which.StatusCode.Should().Be(200, "the Bot Connector token was accepted");
        var click = await _clicked.Task.OrHang("the proposal click");
        click.Should().Be(new ChatThreadClick("teams", "a:1Xq9LmT", "a:1Xq9LmT", "29:1Dana", ProposalId, "approve"));
        _runQuestions.Verify(r => r.ClickAsync(It.IsAny<ChatThreadClick>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Never, "the thread's card took the click");
    }

    [Fact]
    public async Task TeamsEndpoint_RunQuestionChoice_AnswersTheRunWithItsComment()
    {
        string? comment = null;
        _runQuestions.Setup(r => r.ClickAsync(It.IsAny<ChatThreadClick>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback((ChatThreadClick click, string? said, CancellationToken _) => { comment = said; _clicked.TrySetResult(click); })
            .ReturnsAsync(ChatRunClickOutcome.Answered);
        var key = new ChatRunQuestionKey("run-42", "q-3").Value;

        await PostAsync(Activity(key, "Split: the module", ""","comment":"keep the API" """));

        var click = await _clicked.Task.OrHang("the run-question click");
        click.QuestionId.Should().Be(key);
        click.Answer.Should().Be("Split: the module");
        comment.Should().Be("keep the API");
    }

    [Fact]
    public async Task TeamsEndpoint_EmptyMessageWithoutCardData_ReachesNoHandler()
    {
        // The empty-text path returns without starting any work, so nothing can reach a handler after this returns.
        await PostAsync("""{"type":"message","id":"1","from":{"id":"29:1Dana"},"conversation":{"id":"a:1Xq9LmT"}}""");

        _window.VerifyNoOtherCalls();
        _runQuestions.VerifyNoOtherCalls();
    }

    // The activity Teams posts for an Action.Submit click in a personal chat: no text, the button's data in value.
    private static string Activity(string questionId, string answer, string extra = "") => $$"""
        {
          "type": "message",
          "id": "1733671234567",
          "timestamp": "2026-12-08T15:20:34.567Z",
          "localTimestamp": "2026-12-08T16:20:34.567+01:00",
          "channelId": "msteams",
          "serviceUrl": "https://smba.trafficmanager.net/emea/",
          "from": { "id": "29:1Dana", "name": "Dana", "aadObjectId": "6f1c0a52-3d1e-4c1b-9a0e-2b9f4d2c7e11" },
          "conversation": { "conversationType": "personal", "tenantId": "t-1", "id": "a:1Xq9LmT" },
          "recipient": { "id": "28:app-1", "name": "codeably" },
          "textFormat": "plain",
          "locale": "en-US",
          "replyToId": "1733671200000",
          "value": { "questionId": "{{questionId}}", "answer": "{{answer}}"{{extra}} },
          "entities": [ { "locale": "en-US", "country": "US", "platform": "Web", "timezone": "Europe/Berlin", "type": "clientInfo" } ],
          "channelData": { "tenant": { "id": "t-1" }, "source": { "name": "message" }, "legacy": { "replyToId": "1:1abc" } }
        }
        """;

    private async Task<IResult> PostAsync(string activity)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = "https://api.botframework.com" };
        configuration.SigningKeys.Add(_key);
        var urls = new TeamsServiceUrls();
        var options = new TeamsAdapterOptions { AppId = AppId, AppPassword = "p" };
        var services = new ServiceCollection().AddLogging()
            .AddSingleton(new TeamsJwtValidator(AppId, new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration)))
            .AddSingleton(new TeamsAdapter(
                new TeamsApiClient(new HttpClient(), new BotFrameworkTokenProvider(new HttpClient(), options), urls,
                    NullLogger<TeamsApiClient>.Instance),
                new TeamsTypedQuestionTracker(), null!, NullLogger<TeamsAdapter>.Instance))
            .AddScoped(sp => new TeamsInteractionHandler(sp.GetRequiredService<TeamsAdapter>(),
                NullLogger<TeamsInteractionHandler>.Instance, _window.Object, _runQuestions.Object))
            .BuildServiceProvider();
        var ctx = new DefaultHttpContext { RequestServices = services };
        ctx.Request.Headers.Authorization = $"Bearer {Token()}";
        ctx.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(activity));
        return await TeamsEndpoints.HandleTeamsActivityAsync(ctx);
    }

    private string Token() => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        "https://api.botframework.com", AppId, [], DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10),
        new SigningCredentials(_key, SecurityAlgorithms.RsaSha256)));
}
