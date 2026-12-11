namespace Identity.Kyc.Application;

public static class IdentityApplicationErrorCodes
{
    public const string EmailAlreadyRegistered = "EMAIL_ALREADY_REGISTERED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string RefreshTokenInvalid = "REFRESH_TOKEN_INVALID";
    public const string RefreshTokenReuseDetected = "REFRESH_TOKEN_REUSE_DETECTED";
    public const string CountryNotSupported = "COUNTRY_NOT_SUPPORTED";
    public const string WalletProvisioningFailed = "WALLET_PROVISIONING_FAILED";
}

public sealed record RegisterUserCommand(
    string Email,
    string Password,
    string DisplayName,
    DateOnly BirthDate,
    string CountryCode,
    string CreatedIp);

public sealed record LoginCommand(
    string Email,
    string Password,
    string CreatedIp);

public sealed record RefreshSessionCommand(
    string RefreshToken,
    string CreatedIp);

public sealed record AuthSessionResult(
    Guid UserId,
    string DisplayName,
    string CountryCode,
    string KycStatus,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    bool SocialEnabled,
    bool FreerollsEnabled,
    bool RealMoneyEnabled);
