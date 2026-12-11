using Core.Domain;
using Identity.Kyc.Domain;

namespace Identity.Kyc.Application;

internal sealed class LoginUserHandler
{
    private readonly IUserRepository _userRepository;
    private readonly ICountryFeatureFlagRepository _countryFeatureFlagRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenIssuer _accessTokenIssuer;
    private readonly IRefreshTokenProtector _refreshTokenProtector;
    private readonly TimeProvider _timeProvider;

    public LoginUserHandler(
        IUserRepository userRepository,
        ICountryFeatureFlagRepository countryFeatureFlagRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenIssuer accessTokenIssuer,
        IRefreshTokenProtector refreshTokenProtector,
        TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _countryFeatureFlagRepository = countryFeatureFlagRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _accessTokenIssuer = accessTokenIssuer;
        _refreshTokenProtector = refreshTokenProtector;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AuthSessionResult>> HandleAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        string normalizedEmail = AuthSessionFactory.NormalizeEmail(command.Email);

        User? user = await _userRepository.FindByEmailAsync(normalizedEmail, cancellationToken).ConfigureAwait(false);
        if (user is null || !user.IsActive || string.IsNullOrWhiteSpace(command.Password) || !_passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
        {
            return Result.Failure<AuthSessionResult>(
                new DomainError(IdentityApplicationErrorCodes.InvalidCredentials, "Credenciales inválidas."));
        }

        CountryFeatureFlags? countryFlags = await _countryFeatureFlagRepository
            .FindByCountryCodeAsync(user.CountryCode, cancellationToken).ConfigureAwait(false);
        if (countryFlags is null)
        {
            return Result.Failure<AuthSessionResult>(
                new DomainError(IdentityApplicationErrorCodes.CountryNotSupported, "El país no está habilitado."));
        }

        RefreshTokenMaterial refreshMaterial = _refreshTokenProtector.Create();
        Result<RefreshToken> refreshTokenResult = RefreshToken.Issue(
            user.Id,
            EntityId.NewUuidV7(),
            refreshMaterial.TokenSha256Hex,
            nowUtc,
            nowUtc.Add(AuthSessionFactory.RefreshTokenLifetime),
            command.CreatedIp);
        if (refreshTokenResult.IsFailure)
        {
            return Result.Failure<AuthSessionResult>(refreshTokenResult.Error);
        }

        await _refreshTokenRepository.AddAsync(refreshTokenResult.Value, cancellationToken).ConfigureAwait(false);
        AccessTokenIssueResult accessToken = _accessTokenIssuer.Issue(user);
        return Result.Success(AuthSessionFactory.Build(user, countryFlags, accessToken, refreshMaterial.RawToken));
    }
}
