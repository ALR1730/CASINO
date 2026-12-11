using Core.Domain;
using Identity.Kyc.Domain;

namespace Identity.Kyc.Application;

internal sealed class RefreshSessionHandler(
    IUserRepository userRepository,
    ICountryFeatureFlagRepository countryFeatureFlagRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IAccessTokenIssuer accessTokenIssuer,
    IRefreshTokenProtector refreshTokenProtector,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<AuthSessionResult>> HandleAsync(RefreshSessionCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Result.Failure<AuthSessionResult>(AuthSessionFactory.InvalidTokenError);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        string tokenHash = refreshTokenProtector.HashRawToken(command.RefreshToken);
        RefreshToken? existingToken = await refreshTokenRepository.FindByHashAsync(tokenHash, cancellationToken).ConfigureAwait(false);
        if (existingToken is null)
        {
            return Result.Failure<AuthSessionResult>(AuthSessionFactory.InvalidTokenError);
        }

        if (existingToken.RevokedAtUtc is not null)
        {
            await refreshTokenRepository.RevokeFamilyAsync(existingToken.TokenFamilyId, nowUtc, cancellationToken).ConfigureAwait(false);
            return Result.Failure<AuthSessionResult>(AuthSessionFactory.ReuseDetectedError);
        }

        if (nowUtc >= existingToken.ExpiresAtUtc)
        {
            return Result.Failure<AuthSessionResult>(AuthSessionFactory.InvalidTokenError);
        }

        User? user = await userRepository.FindByIdAsync(existingToken.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null || !user.IsActive)
        {
            return Result.Failure<AuthSessionResult>(AuthSessionFactory.InvalidTokenError);
        }

        CountryFeatureFlags? countryFlags = await countryFeatureFlagRepository
            .FindByCountryCodeAsync(user.CountryCode, cancellationToken).ConfigureAwait(false);
        if (countryFlags is null)
        {
            return Result.Failure<AuthSessionResult>(
                new DomainError(IdentityApplicationErrorCodes.CountryNotSupported, "El país no está habilitado."));
        }

        return await RotateAndPersistAsync(existingToken, user, countryFlags, command.CreatedIp, nowUtc, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AuthSessionResult>> RotateAndPersistAsync(
        RefreshToken existingToken,
        User user,
        CountryFeatureFlags countryFlags,
        string createdIp,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        RefreshTokenMaterial refreshMaterial = refreshTokenProtector.Create();
        Result<RefreshToken> rotatedResult = existingToken.Rotate(
            refreshMaterial.TokenSha256Hex, nowUtc, nowUtc.Add(AuthSessionFactory.RefreshTokenLifetime), createdIp);
        if (rotatedResult.IsFailure)
        {
            if (string.Equals(rotatedResult.Error.Code, IdentityErrorCodes.TokenAlreadyRevoked, StringComparison.Ordinal))
            {
                await refreshTokenRepository.RevokeFamilyAsync(existingToken.TokenFamilyId, nowUtc, cancellationToken).ConfigureAwait(false);
                return Result.Failure<AuthSessionResult>(AuthSessionFactory.ReuseDetectedError);
            }

            return Result.Failure<AuthSessionResult>(AuthSessionFactory.InvalidTokenError);
        }

        await using IIdentityTransaction transaction = await unitOfWork.BeginAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await refreshTokenRepository.UpdateAsync(existingToken, cancellationToken).ConfigureAwait(false);
            await refreshTokenRepository.AddAsync(rotatedResult.Value, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }

        AccessTokenIssueResult accessToken = accessTokenIssuer.Issue(user);
        return Result.Success(AuthSessionFactory.Build(user, countryFlags, accessToken, refreshMaterial.RawToken));
    }
}
