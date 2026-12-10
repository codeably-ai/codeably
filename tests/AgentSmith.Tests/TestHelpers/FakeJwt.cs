using System.Text;

namespace AgentSmith.Tests.TestHelpers;

/// <summary>2026-12-10-0e50d: an unsigned JWT-shaped string with the given payload JSON, for lifetime tests.</summary>
internal static class FakeJwt
{
    public static string With(string payloadJson, int signatureLength = 16) =>
        $"{Segment("{\"alg\":\"HS256\",\"typ\":\"JWT\"}")}.{Segment(payloadJson)}.{new string('s', signatureLength)}";

    private static string Segment(string json) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
