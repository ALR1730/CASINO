using System.Security.Cryptography;
using System.Text;
using Identity.Kyc.Application;

namespace WebApi.Gateway.Security;

internal sealed class Sha256RefreshTokenProtector : IRefreshTokenProtector
{
    private const int RawTokenBytes = 48;

    public RefreshTokenMaterial Create()
    {
        string rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(RawTokenBytes));
        return new RefreshTokenMaterial(rawToken, HashRawToken(rawToken));
    }

    public string HashRawToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(hash);
    }
}
