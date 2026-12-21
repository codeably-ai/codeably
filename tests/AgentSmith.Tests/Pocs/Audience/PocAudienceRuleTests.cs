using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: frames are persons only — with a technical connection a PoC must be named and its makers and viewers
/// together at most the smallest max_people; its privacy confirmation covers what was disclosed, so a person or a wider slice
/// added since asks again and a person removed does not. Without a technical connection nothing is refused.
/// </summary>
public sealed class PocAudienceRuleTests
{
    private static readonly PocConnectionFrame Sales = new("sales-db", 3, "sales team only", "orders: region=EU; masked: email");
    private static readonly PocConnectionFrame Wide = new("crm", 10, null, "accounts: all");

    [Fact]
    public void PocAudienceRule_OverFrame_RefusedNamingConnection()
    {
        var audience = Audience(PocSignInModes.Named, "ann", "bob", "cid", "dee");

        var why = PocAudienceRule.WhyNot(audience, [Wide, Sales]);

        why.Should().Contain("'sales-db'").And.Contain("at most 3").And.Contain("sales team only").And.Contain("4 people");
    }

    [Fact]
    public void PocAudienceRule_TechnicalConnection_TenantRefused()
    {
        var why = PocAudienceRule.FrameRefusal("app", PocSignInModes.Tenant, 1, [Wide]);

        why.Should().Contain("'crm'").And.Contain("named");
        PocAudienceRule.FrameRefusal("app", PocSignInModes.Public, 1, [Wide]).Should().NotBeNull();
    }

    [Fact]
    public void PocAudienceRule_NoTechnicalConnection_RefusesNothing() =>
        PocAudienceRule.WhyNot(Audience(PocSignInModes.Tenant, "ann", "bob", "cid", "dee"), []).Should().BeNull();

    [Fact]
    public void PocAudienceRule_Unconfirmed_Refused() =>
        PocAudienceRule.WhyNot(Audience(PocSignInModes.Named, "ann"), [Sales]).Should().Contain("nobody has confirmed");

    [Fact]
    public void PocAudienceRule_ConfirmedThenPersonAdded_AsksAgain_RemovedDoesNot()
    {
        var confirmed = PocPrivacyFingerprint.Confirm(Audience(PocSignInModes.Named, "ann", "bob"), [Sales], "ann", 1);

        PocAudienceRule.WhyNot(Audience(PocSignInModes.Named, "ann", "bob") with { Confirmed = confirmed }, [Sales]).Should().BeNull();
        PocAudienceRule.WhyNot(Audience(PocSignInModes.Named, "ann") with { Confirmed = confirmed }, [Sales]).Should().BeNull();
        PocAudienceRule.WhyNot(Audience(PocSignInModes.Named, "ann", "bob", "cid") with { Confirmed = confirmed }, [Sales])
            .Should().Contain("'cid' joined its audience");
    }

    [Fact]
    public void PocAudienceRule_SliceWidened_AsksAgain()
    {
        var confirmed = PocPrivacyFingerprint.Confirm(Audience(PocSignInModes.Named, "ann"), [Sales], "ann", 1);
        var widened = Sales with { Disclosure = "orders: all regions; masked: none" };

        PocAudienceRule.WhyNot(Audience(PocSignInModes.Named, "ann") with { Confirmed = confirmed }, [widened])
            .Should().Contain("'sales-db' now discloses other data");
    }

    [Fact]
    public void PocPrivacyFingerprint_Token_ChangesWithTheAudience()
    {
        var two = PocPrivacyFingerprint.Token(Audience(PocSignInModes.Named, "ann", "bob"), [Sales]);

        PocPrivacyFingerprint.Token(Audience(PocSignInModes.Named, "bob", "ann"), [Sales]).Should().Be(two);
        PocPrivacyFingerprint.Token(Audience(PocSignInModes.Named, "ann"), [Sales]).Should().NotBe(two);
    }

    internal static PocAudience Audience(string mode, params string[] people) =>
        new(7, "app", mode, [.. people.Select(p => new PocAudienceMember($"viewer:{p}", p))], null);
}
