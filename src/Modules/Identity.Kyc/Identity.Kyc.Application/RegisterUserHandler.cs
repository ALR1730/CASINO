using Core.Domain;
using Identity.Kyc.Domain;

namespace Identity.Kyc.Application;

internal sealed class RegisterUserHandler(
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
    private const string DomainPrecheckHashPlaceholder = "precheck";

    public async Task<Result<AuthSessionResult>> HandleAsync(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Password))
        {
            return Result.Failure<AuthSessionResult>(
                new DomainError(IdentityErrorCodes.InvalidPasswordHash, "La contraseña es obligatoria."));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        Result<User> precheck = User.Register(
            command.Email, command.DisplayName, DomainPrecheckHashPlaceholder, command.BirthDate, command.CountryCode, nowUtc);
        if (precheck.IsFailure)
        {
            return Result.Failure<AuthSessionResult>(precheck.Error);
        }

        CountryFeatureFlags? countryFlags = await countryFeatureFlagRepository
            .FindByCountryCodeAsync(precheck.Value.CountryCode, cancellationToken).ConfigureAwait(false);
        if (countryFlags is null)
        {
            return Result.Failure<AuthSessionResult>(
                new DomainError(IdentityApplicationErrorCodes.CountryNotSupported, "El país no está habilitado para registro."));
        }

        User? existingUser = await userRepository.FindByEmailAsync(precheck.Value.Email, cancellationToken).ConfigureAwait(false);
        if (existingUser is not null)
        {
            return Result.Failure<AuthSessionResult>(
                new DomainError(IdentityApplicationErrorCodes.EmailAlreadyRegistered, "El correo electrónico ya está registrado."));
        }

        string passwordHash = passwordHasher.HashPassword(command.Password);
        User user = User.Register(command.Email, command.DisplayName, passwordHash, command.BirthDate, command.CountryCode, nowUtc).Value;
        RefreshTokenMaterial refreshMaterial = refreshTokenProtector.Create();
        Result<RefreshToken> refreshTokenResult = RefreshToken.Issue(
            user.Id, EntityId.NewUuidV7(), refreshMaterial.TokenSha256Hex, nowUtc, nowUtc.Add(AuthSessionFactory.RefreshTokenLifetime), command.CreatedIp);
        if (refreshTokenResult.IsFailure)
        {
            return Result.Failure<AuthSessionResult>(refreshTokenResult.Error);
        }

        Result commitResult = await PersistRegistrationAsync(user, refreshTokenResult.Value, cancellationToken).ConfigureAwait(false);
        if (commitResult.IsFailure)
        {
            return Result.Failure<AuthSessionResult>(commitResult.Error);
        }

        AccessTokenIssueResult accessToken = accessTokenIssuer.Issue(user);
        return Result.Success(AuthSessionFactory.Build(user, countryFlags, accessToken, refreshMaterial.RawToken));
    }

    private async Task<Result> PersistRegistrationAsync(User user, RefreshToken refreshToken, CancellationToken cancellationToken)
    {
        await using IIdentityTransaction transaction = await unitOfWork.BeginAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await userRepository.AddAsync(user, cancellationToken).ConfigureAwait(false);
            Result walletResult = await welcomeWalletProvisioner
                .ProvisionAsync(user.Id, $"welcome-bonus:{user.Id}", cancellationToken).ConfigureAwait(false);
            if (walletResult.IsFailure)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return Result.Failure(
                    new DomainError(IdentityApplicationErrorCodes.WalletProvisioningFailed, "No se pudo provisionar la billetera inicial."));
            }

            await refreshTokenRepository.AddAsync(refreshToken, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }
}
