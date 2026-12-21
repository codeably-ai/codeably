using AgentSmith.Server.Services.Connections.Requests;
using FluentAssertions;

namespace AgentSmith.Tests.DataAccess.Requests;

/// <summary>2026-12-21-09b1b: the admin's PowerShell — every value single-quoted, and a value that is not a plain address or
/// name refused rather than quoted around.</summary>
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

        text.Should().Contain("appId eq 'mail-reader'").And.Contain("Remove-MgServicePrincipalAppRoleAssignment").And.Contain("full_access_as_app");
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
    public void ConnectionRequestSteps_QuoteInMailbox_Refused(string mailbox)
    {
        _steps.Scope("mail-reader", mailbox).Text.Should().BeNull();
        _steps.Mailbox(mailbox, ["Inbox"], "ann@example.test", 7, "desk").Refusal.Should().Contain("not a plain address or name");
        _steps.Mailbox("support@example.test", [mailbox], "ann@example.test", 7, "desk").Text.Should().BeNull();
        _steps.Mailbox("support@example.test", ["Inbox"], mailbox, 7, "desk").Text.Should().BeNull();
    }
}
