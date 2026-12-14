using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-14-666cd: what a preview's render knows of the PoC's variables — SHA-256 hex over each variable's name, kind and
/// set time in name order, never a value; a reserved name is not the PoC's to set and is left out. It joins Poc.PreviewRendered, so a variable set, changed or deleted makes an up
/// preview's render stale and it is rendered again (<see cref="PocPreviewFrame.Rendered"/>). 64 characters, so the stamp
/// fits the column without a migration.
/// </summary>
public sealed class PocVariablesStamp(IPocVariableStates states)
{
    public async Task<string> OfAsync(long pocId, CancellationToken ct)
    {
        var text = new StringBuilder();
        foreach (var variable in (await states.ReadAsync(pocId, ct)).Where(v => !PocPreviewAppSecrets.IsReserved(v.Name)).OrderBy(v => v.Name, StringComparer.Ordinal))
            text.Append(variable.Name).Append('\n').Append(variable.Secret ? 's' : 'p').Append('\n')
                .Append(variable.SetAt.UtcTicks.ToString(CultureInfo.InvariantCulture)).Append('\n');
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
