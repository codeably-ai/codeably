using System.Text;

namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>
/// 2026-12-21-09b1b: the exact Exchange Online and Microsoft Graph PowerShell an admin runs for what codeably cannot grant —
/// a technical mail app's management scope (a no_access Test), removing a tenant-wide Entra grant (an unrestricted one), and
/// a person's Reviewer rights on a delegated connection's folders. Every value goes in single quotes; a value that is not a
/// plain address or name (any of ' " ` $ ; or a line break) is refused, never quoted around.
/// </summary>
internal sealed class ConnectionRequestSteps
{
    public const string EnterpriseAppObjectId = "<ENTERPRISE_APP_OBJECT_ID>";
    private static readonly char[] Unsafe = ['\'', '"', '`', '$', ';', '\r', '\n'];

    public RequestSteps Scope(string clientId, string mailbox)
    {
        if (Refusal(("client id", clientId), ("mailbox", mailbox)) is { } refused) return RequestSteps.Refused(refused);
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
        if (Refusal(("client id", clientId)) is { } refused) return RequestSteps.Refused(refused);
        return new(new StringBuilder()
            .AppendLine("# The app holds a tenant-wide mail permission consented in Entra. Remove that admin consent:")
            .AppendLine($"# Entra > Enterprise applications > the app with client id {clientId} > Permissions: remove Mail.Read (Application) and any other Mail.* or full_access_as_app grant.")
            .AppendLine("# Or with Microsoft Graph PowerShell, for Microsoft Graph's Mail.* application permissions:")
            .AppendLine("Connect-MgGraph -Scopes 'AppRoleAssignment.ReadWrite.All'")
            .AppendLine($"$app = Get-MgServicePrincipal -Filter \"appId eq '{clientId}'\"")
            .AppendLine("$graph = Get-MgServicePrincipal -Filter \"appId eq '00000003-0000-0000-c000-000000000000'\"")
            .AppendLine("Get-MgServicePrincipalAppRoleAssignment -ServicePrincipalId $app.Id | Where-Object { $_.ResourceId -eq $graph.Id -and ($graph.AppRoles | Where-Object Id -eq $_.AppRoleId).Value -like 'Mail.*' } | ForEach-Object { Remove-MgServicePrincipalAppRoleAssignment -ServicePrincipalId $app.Id -AppRoleAssignmentId $_.Id }")
            .AppendLine("# Then grant Application Mail.Read through an Exchange management scope (the scope steps) and run the Test again.")
            .ToString(), null);
    }

    public RequestSteps Mailbox(string mailbox, IReadOnlyList<string> folders, string upn, long pocId, string pocTitle)
    {
        ArgumentNullException.ThrowIfNull(folders);
        if (Refusal([("mailbox", mailbox), ("user", upn), .. folders.Select(f => ("folder", f))]) is { } refused) return RequestSteps.Refused(refused);
        var text = new StringBuilder()
            .AppendLine($"# {upn} asks to read {mailbox} in PoC {pocId} ({OneLine(pocTitle)}).")
            .AppendLine("Connect-ExchangeOnline");
        foreach (var folder in folders)
            text.AppendLine($"Add-MailboxFolderPermission -Identity '{mailbox}:\\{folder}' -User '{upn}' -AccessRights Reviewer");
        return new(text.AppendLine($"Add-MailboxFolderPermission -Identity '{mailbox}' -User '{upn}' -AccessRights FolderVisible").ToString(), null);
    }

    private static string? Refusal(params (string Name, string? Value)[] values) =>
        values.FirstOrDefault(v => string.IsNullOrWhiteSpace(v.Value) || v.Value.IndexOfAny(Unsafe) >= 0) is { Name: not null } bad
            ? $"The {bad.Name} '{bad.Value}' is not a plain address or name (it is empty or holds one of ' \" ` $ ; or a line break), so no steps are written for it."
            : null;

    private static string OneLine(string text) => string.Join(' ', (text ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
}
