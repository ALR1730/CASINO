using Core.Domain;
using Identity.Kyc.Domain;

namespace Identity.Kyc.Application;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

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
}

public interface IKycProvider
{
    Task<Result<string>> CreateVerificationSessionAsync(Guid userId, CancellationToken cancellationToken = default);
}
