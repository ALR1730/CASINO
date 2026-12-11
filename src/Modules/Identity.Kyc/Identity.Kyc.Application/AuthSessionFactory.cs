using Core.Domain;
using Identity.Kyc.Domain;

namespace Identity.Kyc.Application;

internal static class AuthSessionFactory
{
    internal static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    internal static readonly DomainError InvalidTokenError =
        new(IdentityApplicationErrorCodes.RefreshTokenInvalid, "El refresh token no es válido.");

    internal static readonly DomainError ReuseDetectedError =
        new(IdentityApplicationErrorCodes.RefreshTokenReuseDetected, "Se detectó reuso de refresh token.");

    public static AuthSessionResult Build(
        User user,
        CountryFeatureFlags countryFlags,
        AccessTokenIssueResult accessToken,
        string refreshTokenRaw)
    {
        return new AuthSessionResult(
            user.Id,
            user.DisplayName,
            user.CountryCode,
            user.KycState.ToString(),
            accessToken.AccessToken,
            refreshTokenRaw,
            accessToken.ExpiresAtUtc,
            countryFlags.SocialEnabled,
            countryFlags.FreerollsEnabled,
            countryFlags.RealMoneyEnabled);
    }

    public static string NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();
}
