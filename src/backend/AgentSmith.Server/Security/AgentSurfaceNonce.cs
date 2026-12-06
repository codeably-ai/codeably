using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Dialogue;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-06-9801a: the per-process secret that marks a spec-dialog message as sent by an agent over the MCP talk
/// endpoint. Minted at random when the process starts and never written anywhere: the MCP route invoker sends it to
/// this same process's loopback address in <see cref="Header"/>, and the ingest compares it in constant time. A
/// credential is no marker — every route accepts a PAT or a JWT — so only a presented nonce makes a turn an agent's.
/// </summary>
internal sealed class AgentSurfaceNonce
{
    internal const string Header = "X-Codeably-Surface-Nonce";

    private const int SizeInBytes = 32; // not a limit: the nonce's entropy, 256 bits

    private readonly byte[] _expected;

    public AgentSurfaceNonce()
    {
        Value = Convert.ToHexString(RandomNumberGenerator.GetBytes(SizeInBytes));
        _expected = Encoding.ASCII.GetBytes(Value);
    }

    /// <summary>The nonce as the header carries it.</summary>
    public string Value { get; }

    /// <summary>Agent when the presented header value is this process's nonce; Person for none or any other.</summary>
    public TurnSurface SurfaceOf(string? presented)
    {
        if (string.IsNullOrEmpty(presented)) return TurnSurface.Person;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(presented), _expected)
            ? TurnSurface.Agent
            : TurnSurface.Person;
    }
}
