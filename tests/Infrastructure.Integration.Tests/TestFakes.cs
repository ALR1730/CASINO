using System.Security.Cryptography;
using System.Text;
using Core.Domain;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;

namespace Infrastructure.Integration.Tests;

internal sealed class TestPasswordHasher : IPasswordHasher
{
    public string HashPassword(string plainTextPassword) => $"test-hash:{plainTextPassword}";

    public bool VerifyPassword(string plainTextPassword, string passwordHash) =>
        string.Equals(HashPassword(plainTextPassword), passwordHash, StringComparison.Ordinal);
}

internal sealed class TestAccessTokenIssuer : IAccessTokenIssuer
{
    public AccessTokenIssueResult Issue(User user) =>
        new($"access-token:{user.Id}", DateTimeOffset.UtcNow.AddMinutes(15), Guid.NewGuid().ToString("N"));
}

internal sealed class TestRefreshTokenProtector : IRefreshTokenProtector
{
    public RefreshTokenMaterial Create()
    {
        string rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        return new RefreshTokenMaterial(rawToken, HashRawToken(rawToken));
    }

    public string HashRawToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();
}

internal sealed class TestWelcomeWalletProvisionerAdapter(Finance.Ledger.Application.WelcomeWalletProvisioningService service)
    : IWelcomeWalletProvisioner
{
    public Task<Result> ProvisionAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken = default) =>
        service.ProvisionAsync(userId, idempotencyKey, cancellationToken);
}

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
