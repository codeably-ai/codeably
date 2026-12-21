using System.Text;
using System.Text.RegularExpressions;

namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>
/// 2026-12-21-09b1b: the exact Exchange Online and Microsoft Graph PowerShell an admin runs for what codeably cannot grant —
/// a technical mail app's management scope (a no_access Test), removing a tenant-wide Entra grant (an unrestricted one), and
/// a person's Reviewer rights on a delegated connection's folders. Every value goes in single quotes and must match an allow
/// pattern first — PowerShell also reads the typographic quotes (‘ ’ ‚ ‛ “ ” „) as quotes, so a deny list cannot be complete:
/// an address is local@domain over [A-Za-z0-9._%+-] and dot-separated [A-Za-z0-9-] labels, a client id is [A-Za-z0-9._-],
/// a folder letters, digits, space and . _ - \ ( ). Anything else is refused with the reason, and no steps are written.
/// </summary>
internal sealed class ConnectionRequestSteps
{
    public const string EnterpriseAppObjectId = "<ENTERPRISE_APP_OBJECT_ID>";
    private static readonly (Regex Pattern, string Shape) Address = (new Regex(@"\A[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+\z", RegexOptions.CultureInvariant), "address (local@domain of letters, digits and . _ % + -)");
    private static readonly (Regex Pattern, string Shape) ClientId = (new Regex(@"\A[A-Za-z0-9._-]+\z", RegexOptions.CultureInvariant), "client id (letters, digits and . _ -)");
    private static readonly (Regex Pattern, string Shape) Folder = (new Regex(@"\A[\p{L}\p{N} ._\-\\()]+\z", RegexOptions.CultureInvariant), "folder name (letters, digits, space and . _ - \\ ( ))");

    public RequestSteps Scope(string clientId, string mailbox)
    {
        if (Refusal(("client id", clientId, ClientId), ("mailbox", mailbox, Address)) is { } refused) return RequestSteps.Refused(refused);
        var scope = $"codeably {mailbox}";
        return new(new StringBuilder()
            .AppendLine("Connect-ExchangeOnline")
            .AppendLine($"# {EnterpriseAppObjectId}: the object id of the app under Entra > Enterprise applications (not App registrations). Skip this line when the service principal exists.")
            .AppendLine($"New-ServicePrincipal -AppId '{clientId}' -ObjectId '{EnterpriseAppObjectId}'")
            .AppendLine($"New-ManagementScope -Name '{scope}' -RecipientRestrictionFilter \"PrimarySmtpAddress -eq '{mailbox}'\"")
            .AppendLine($"New-ManagementRoleAssignment -App '{clientId}' -Role 'Application Mail.Read' -CustomResourceScope '{scope}'")
            .AppendLine($"Test-ServicePrincipalAuthorization -Identity '{clientId}' -Resource '{mailbox}'")
            .ToString(), null);
    }

    public RequestSteps Unrestricted(string clientId)
    {
        if (Refusal(("client id", clientId, ClientId)) is { } refused) return RequestSteps.Refused(refused);
        return new(new StringBuilder()
            .AppendLine("# The app holds a tenant-wide mail permission consented in Entra. Remove that admin consent:")
            .AppendLine($"# Entra > Enterprise applications > the app with client id {clientId} > Permissions: remove Mail.*, MailboxItem.* and MailboxFolder.* (Application, Microsoft Graph) and every Office 365 Exchange Online permission (full_access_as_app, EWS.AccessAsApp).")
            .AppendLine("# Or with Microsoft Graph PowerShell:")
            .AppendLine("Connect-MgGraph -Scopes 'AppRoleAssignment.ReadWrite.All'")
            .AppendLine($"$app = Get-MgServicePrincipal -Filter \"appId eq '{clientId}'\"")
            .AppendLine("$graph = Get-MgServicePrincipal -Filter \"appId eq '00000003-0000-0000-c000-000000000000'\"")
            .AppendLine("$exchange = Get-MgServicePrincipal -Filter \"appId eq '00000002-0000-0ff1-ce00-000000000000'\"")
            .AppendLine("Get-MgServicePrincipalAppRoleAssignment -ServicePrincipalId $app.Id | Where-Object { $_.ResourceId -eq $exchange.Id -or ($_.ResourceId -eq $graph.Id -and ($graph.AppRoles | Where-Object Id -eq $_.AppRoleId).Value -match '^(Mail|MailboxItem|MailboxFolder)\\.') } | ForEach-Object { Remove-MgServicePrincipalAppRoleAssignment -ServicePrincipalId $app.Id -AppRoleAssignmentId $_.Id }")
            .AppendLine("# Then grant Application Mail.Read through an Exchange management scope (the scope steps) and run the Test again.")
            .ToString(), null);
    }

    public RequestSteps Mailbox(string mailbox, IReadOnlyList<string> folders, string upn, long pocId, string pocTitle)
    {
        ArgumentNullException.ThrowIfNull(folders);
        if (Refusal([("mailbox", mailbox, Address), ("user", upn, Address), .. folders.Select(f => ("folder", f, Folder))]) is { } refused) return RequestSteps.Refused(refused);
        var text = new StringBuilder()
            .AppendLine($"# {upn} asks to read {mailbox} in PoC {pocId} ({OneLine(pocTitle)}).")
            .AppendLine("Connect-ExchangeOnline");
        foreach (var folder in folders)
            text.AppendLine($"Add-MailboxFolderPermission -Identity '{mailbox}:\\{folder}' -User '{upn}' -AccessRights Reviewer");
        return new(text.AppendLine($"Add-MailboxFolderPermission -Identity '{mailbox}' -User '{upn}' -AccessRights FolderVisible").ToString(), null);
    }

    private static string? Refusal(params (string Name, string? Value, (Regex Pattern, string Shape) Rule)[] values) =>
        values.FirstOrDefault(v => string.IsNullOrWhiteSpace(v.Value) || !v.Rule.Pattern.IsMatch(v.Value)) is { Name: not null } bad
            ? $"The {bad.Name} '{OneLine(bad.Value!)}' is not a plain {bad.Rule.Shape}, so no PowerShell is written for it; grant it by hand in the Exchange admin center."
            : null;

    private static string OneLine(string text) => string.Join(' ', (text ?? string.Empty).Split(['\r', '\n', '\u0085', '\u2028', '\u2029'], StringSplitOptions.RemoveEmptyEntries));
}
