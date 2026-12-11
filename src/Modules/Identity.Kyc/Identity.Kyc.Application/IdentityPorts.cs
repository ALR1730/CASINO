using Core.Domain;
using Identity.Kyc.Domain;

namespace Identity.Kyc.Application;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(User user, CancellationToken cancellationToken = default);
}

public interface ICountryFeatureFlagRepository
{
    Task<CountryFeatureFlags?> FindByCountryCodeAsync(string countryCode, CancellationToken cancellationToken = default);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> FindByHashAsync(string tokenSha256Hex, CancellationToken cancellationToken = default);

    Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default);

    Task UpdateAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RefreshToken>> ListByFamilyIdAsync(Guid tokenFamilyId, CancellationToken cancellationToken = default);

    Task RevokeFamilyAsync(Guid tokenFamilyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default);
}

public interface IKycProvider
{
    Task<Result<string>> CreateVerificationSessionAsync(Guid userId, CancellationToken cancellationToken = default);
}

public interface IPasswordHasher
{
    string HashPassword(string plainTextPassword);

    bool VerifyPassword(string plainTextPassword, string passwordHash);
}

public interface IAccessTokenIssuer
{
    AccessTokenIssueResult Issue(User user);
}

public sealed record AccessTokenIssueResult(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    string TokenId);

public interface IRefreshTokenProtector
{
    RefreshTokenMaterial Create();

    string HashRawToken(string rawToken);
}

public sealed record RefreshTokenMaterial(
    string RawToken,
    string TokenSha256Hex);

public interface IWelcomeWalletProvisioner
{
    Task<Result> ProvisionAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken = default);
}

public interface IIdentityUnitOfWork
{
    Task<IIdentityTransaction> BeginAsync(CancellationToken cancellationToken = default);
}

public interface IIdentityTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}
