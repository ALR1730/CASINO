using System.Security.Cryptography;
using System.Text;

namespace Identity.Kyc.Application.Tests;

internal static class TestTokens
{
    public static string Sha256Hex(string rawToken)
    {
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(digest).ToLowerInvariant();
    }
}
