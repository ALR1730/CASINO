using Core.Domain;

namespace Identity.Kyc.Application;

public sealed class AuthService
{
    private readonly RegisterUserHandler _registerHandler;
    private readonly LoginUserHandler _loginHandler;
    private readonly RefreshSessionHandler _refreshHandler;

    public AuthService(
        IUserRepository userRepository,
        ICountryFeatureFlagRepository countryFeatureFlagRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenIssuer accessTokenIssuer,
        IRefreshTokenProtector refreshTokenProtector,
        IWelcomeWalletProvisioner welcomeWalletProvisioner,
        IIdentityUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(userRepository);
        ArgumentNullException.ThrowIfNull(countryFeatureFlagRepository);
        ArgumentNullException.ThrowIfNull(refreshTokenRepository);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(accessTokenIssuer);
        ArgumentNullException.ThrowIfNull(refreshTokenProtector);
        ArgumentNullException.ThrowIfNull(welcomeWalletProvisioner);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _registerHandler = new RegisterUserHandler(
            userRepository, countryFeatureFlagRepository, refreshTokenRepository, passwordHasher,
            accessTokenIssuer, refreshTokenProtector, welcomeWalletProvisioner, unitOfWork, timeProvider);
        _loginHandler = new LoginUserHandler(
            userRepository, countryFeatureFlagRepository, refreshTokenRepository, passwordHasher,
            accessTokenIssuer, refreshTokenProtector, timeProvider);
        _refreshHandler = new RefreshSessionHandler(
            userRepository, countryFeatureFlagRepository, refreshTokenRepository,
            accessTokenIssuer, refreshTokenProtector, unitOfWork, timeProvider);
    }

    public Task<Result<AuthSessionResult>> RegisterAsync(RegisterUserCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return _registerHandler.HandleAsync(command, cancellationToken);
    }

    public Task<Result<AuthSessionResult>> LoginAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return _loginHandler.HandleAsync(command, cancellationToken);
    }

    public Task<Result<AuthSessionResult>> RefreshAsync(RefreshSessionCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return _refreshHandler.HandleAsync(command, cancellationToken);
    }
}
