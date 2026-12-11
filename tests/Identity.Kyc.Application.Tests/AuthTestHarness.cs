using Core.Domain;
using Identity.Kyc.Domain;

namespace Identity.Kyc.Application.Tests;

internal sealed class AuthTestHarness
{
    public AuthTestHarness()
    {
        ReferenceNow = new DateTimeOffset(2026, 5, 15, 0, 0, 0, TimeSpan.Zero);
        TimeProvider = new FixedTimeProvider(ReferenceNow);
        Users = new FakeUserRepository();
        CountryFlags = new FakeCountryFeatureFlagRepository();
        RefreshTokens = new FakeRefreshTokenRepository();
        PasswordHasher = new FakePasswordHasher();
        RefreshTokenProtector = new FakeRefreshTokenProtector();
        WalletProvisioner = new FakeWelcomeWalletProvisioner();
        UnitOfWork = new FakeIdentityUnitOfWork();
        AccessTokens = new FakeAccessTokenIssuer(ReferenceNow.AddMinutes(AuthTestData.AccessTokenTtlMinutes));
    }

    public DateTimeOffset ReferenceNow { get; }
    public FixedTimeProvider TimeProvider { get; }
    public FakeUserRepository Users { get; }
    public FakeCountryFeatureFlagRepository CountryFlags { get; }
    public FakeRefreshTokenRepository RefreshTokens { get; }
    public FakePasswordHasher PasswordHasher { get; }
    public FakeRefreshTokenProtector RefreshTokenProtector { get; }
    public FakeWelcomeWalletProvisioner WalletProvisioner { get; }
    public FakeIdentityUnitOfWork UnitOfWork { get; }
    public FakeAccessTokenIssuer AccessTokens { get; }
    public DateOnly TodayUtc => DateOnly.FromDateTime(ReferenceNow.UtcDateTime);

    public AuthService CreateService() => new(
        Users, CountryFlags, RefreshTokens, PasswordHasher, AccessTokens,
        RefreshTokenProtector, WalletProvisioner, UnitOfWork, TimeProvider);

    public CountryFeatureFlags SeedSupportedCountry(string countryCode, bool socialEnabled = true, bool freerollsEnabled = true)
    {
        Result<CountryFeatureFlags> flags = CountryFeatureFlags.CreatePhaseOne(
            countryCode, socialEnabled, freerollsEnabled, ReferenceNow);
        if (flags.IsFailure)
        {
            throw new InvalidOperationException($"País de prueba inválido: {flags.Error.Code}");
        }

        CountryFlags.Seed(flags.Value);
        return flags.Value;
    }

    public User SeedAdultUser(
        string email = AuthTestData.Email,
        string password = AuthTestData.Password,
        string displayName = AuthTestData.DisplayName,
        string countryCode = AuthTestData.CountryCode,
        DateOnly? birthDate = null)
    {
        Result<User> user = User.Register(
            email, displayName, PasswordHasher.HashPassword(password),
            birthDate ?? new DateOnly(1990, 1, 1), countryCode, ReferenceNow);
        if (user.IsFailure)
        {
            throw new InvalidOperationException($"Usuario de prueba inválido: {user.Error.Code}");
        }

        Users.Seed(user.Value);
        return user.Value;
    }

    public RefreshToken SeedActiveRefreshToken(User user, string rawToken, DateTimeOffset? createdAtUtc = null)
    {
        Result<RefreshToken> issued = RefreshToken.Issue(
            user.Id, EntityId.NewUuidV7(), TestTokens.Sha256Hex(rawToken),
            createdAtUtc ?? ReferenceNow.AddMinutes(-5), ReferenceNow.AddDays(7), AuthTestData.ClientIp);
        if (issued.IsFailure)
        {
            throw new InvalidOperationException($"Refresh token de prueba inválido: {issued.Error.Code}");
        }

        RefreshTokens.Seed(issued.Value);
        return issued.Value;
    }
}
