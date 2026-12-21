using AgentSmith.Server.Services.Connections.Requests;
using FluentAssertions;

namespace AgentSmith.Tests.DataAccess.Requests;

/// <summary>2026-12-21-09b1b: the admin's PowerShell — every value single-quoted, and a value outside the allow patterns
/// (typographic quotes included, which PowerShell reads as quotes too) refused rather than quoted around.</summary>
public sealed class ConnectionRequestStepsTests
{
    private readonly ConnectionRequestSteps _steps = new();

    [Fact]
    public void ConnectionRequestSteps_Scope_NamesAppMailboxAndPlaceholder()
    {
        var text = _steps.Scope("mail-reader", "support@example.test").Text;

        text.Should().Contain("New-ServicePrincipal -AppId 'mail-reader' -ObjectId '<ENTERPRISE_APP_OBJECT_ID>'")
            .And.Contain("Enterprise applications")
            .And.Contain("-RecipientRestrictionFilter \"PrimarySmtpAddress -eq 'support@example.test'\"")
            .And.Contain("New-ManagementRoleAssignment -App 'mail-reader' -Role 'Application Mail.Read' -CustomResourceScope 'codeably support@example.test'")
            .And.Contain("Test-ServicePrincipalAuthorization -Identity 'mail-reader' -Resource 'support@example.test'");
    }

    [Fact]
    public void ConnectionRequestSteps_Unrestricted_RemovesTheEntraConsent()
    {
        var text = _steps.Unrestricted("mail-reader").Text;

        text.Should().Contain("appId eq 'mail-reader'").And.Contain("Remove-MgServicePrincipalAppRoleAssignment").And.Contain("full_access_as_app")
            .And.Contain("00000002-0000-0ff1-ce00-000000000000").And.Contain("MailboxItem");
    }

    [Fact]
    public void ConnectionRequestSteps_Mailbox_ReviewerPerFolderAndFolderVisible()
    {
        var text = _steps.Mailbox("support@example.test", ["Inbox", "Orders"], "ann@example.test", 7, "Order\ndesk").Text!;

        text.Should().Contain("Add-MailboxFolderPermission -Identity 'support@example.test:\\Inbox' -User 'ann@example.test' -AccessRights Reviewer")
            .And.Contain("Add-MailboxFolderPermission -Identity 'support@example.test:\\Orders' -User 'ann@example.test' -AccessRights Reviewer")
            .And.Contain("Add-MailboxFolderPermission -Identity 'support@example.test' -User 'ann@example.test' -AccessRights FolderVisible")
            .And.Contain("PoC 7 (Order desk)");
        text.Split('\n').Should().OnlyContain(line => !line.StartsWith("desk", StringComparison.Ordinal), "a PoC title cannot break out of its comment");
    }

    [Theory]
    [InlineData("support'@example.test")]
    [InlineData("support\"@example.test")]
    [InlineData("support`@example.test")]
    [InlineData("$support@example.test")]
    [InlineData("support@example.test; Remove-Mailbox x")]
    [InlineData("support@example.test\nRemove-Mailbox x")]
    [InlineData("support@example.test\n")]
    [InlineData("support\u2019@example.test")]
    [InlineData("support\u201C@example.test")]
    [InlineData("support\u201E@example.test")]
    [InlineData("support\u201B@example.test")]
    [InlineData("O\u2019Brien@example.test")]
    [InlineData("Ann O'Brien")]
    public void ConnectionRequestSteps_QuoteInMailbox_Refused(string mailbox)
    {
        _steps.Scope("mail-reader", mailbox).Text.Should().BeNull();
        _steps.Mailbox(mailbox, ["Inbox"], "ann@example.test", 7, "desk").Refusal.Should().Contain("is not a plain address");
        _steps.Mailbox("support@example.test", [mailbox], "ann@example.test", 7, "desk").Refusal.Should().Contain("is not a plain folder name");
        _steps.Mailbox("support@example.test", ["Inbox"], mailbox, 7, "desk").Refusal.Should().Contain("The user");
    }

    [Theory]
    [InlineData("mail\u2018reader")]
    [InlineData("mail\u201Areader")]
    [InlineData("mail reader")]
    public void ConnectionRequestSteps_ClientIdOutsideTheAllowSet_Refused(string clientId)
    {
        _steps.Scope(clientId, "support@example.test").Refusal.Should().Contain("is not a plain client id");
        _steps.Unrestricted(clientId).Text.Should().BeNull();
    }

    [Fact]
    public void ConnectionRequestSteps_PlainValues_Allowed()
    {
        _steps.Mailbox("first.last+orders@mail.example.test", ["Gel\u00F6schte Elemente", "Inbox\\Orders (2026)"], "o_brien-1%x@example.test", 7, "desk")
            .Text.Should().Contain("'first.last+orders@mail.example.test:\\Gel\u00F6schte Elemente'").And.Contain("-User 'o_brien-1%x@example.test'");
        _steps.Scope("4b1c2d3e-0000-4000-8000-000000000001", "support@example.test").Text.Should().NotBeNull();
    }
}
