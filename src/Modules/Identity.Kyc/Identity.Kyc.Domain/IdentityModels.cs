using Core.Domain;

namespace Identity.Kyc.Domain;

public enum KycStatus
{
    NotStarted = 0,
    Pending = 1,
    Verified = 2,
    Rejected = 3
}

public static class IdentityErrorCodes
{
    public const string UnderageNotAllowed = "UNDERAGE_NOT_ALLOWED";
    public const string InvalidEmail = "INVALID_EMAIL";
    public const string InvalidDisplayName = "INVALID_DISPLAY_NAME";
    public const string InvalidPasswordHash = "INVALID_PASSWORD_HASH";
    public const string InvalidCountryCode = "INVALID_COUNTRY_CODE";
    public const string InvalidUserId = "INVALID_USER_ID";
    public const string InvalidTokenFamilyId = "INVALID_TOKEN_FAMILY_ID";
    public const string InvalidTokenHash = "INVALID_TOKEN_HASH";
    public const string InvalidTokenExpiry = "INVALID_TOKEN_EXPIRY";
    public const string InvalidCreatedIp = "INVALID_CREATED_IP";
    public const string TokenAlreadyRevoked = "TOKEN_ALREADY_REVOKED";
    public const string TokenExpired = "TOKEN_EXPIRED";
}

internal static class IdentityValidationRules
{
    public static bool TryNormalizeCountryCode(string? rawCountryCode, out string normalizedCode)
    {
        normalizedCode = string.Empty;
        if (string.IsNullOrWhiteSpace(rawCountryCode))
        {
            return false;
        }

        string candidate = rawCountryCode.Trim().ToUpperInvariant();
        if (candidate.Length != CountryFeatureFlags.IsoCountryCodeLength ||
            !char.IsAsciiLetterUpper(candidate[0]) ||
            !char.IsAsciiLetterUpper(candidate[1]))
        {
            return false;
        }

        normalizedCode = candidate;
        return true;
    }

    public static bool TryNormalizeEmail(string? rawEmail, out string normalizedEmail)
    {
        normalizedEmail = string.Empty;
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            return false;
        }

        string trimmed = rawEmail.Trim();
        if (trimmed.Length > User.MaxEmailLength || trimmed.Contains(' ', StringComparison.Ordinal))
        {
            return false;
        }

        int atIndex = trimmed.IndexOf('@', StringComparison.Ordinal);
        bool hasSingleValidAt = atIndex > 0 &&
                                atIndex < trimmed.Length - 1 &&
                                trimmed.IndexOf('@', atIndex + 1) < 0;
        if (!hasSingleValidAt)
        {
            return false;
        }

        normalizedEmail = trimmed.ToLowerInvariant();
        return true;
    }

    public static bool TryNormalizeDisplayName(string? rawDisplayName, out string normalizedDisplayName)
    {
        normalizedDisplayName = string.Empty;
        if (string.IsNullOrWhiteSpace(rawDisplayName))
        {
            return false;
        }

        string trimmed = rawDisplayName.Trim();
        if (trimmed.Length < User.MinDisplayNameLength || trimmed.Length > User.MaxDisplayNameLength)
        {
            return false;
        }

        normalizedDisplayName = trimmed;
        return true;
    }

    public static bool TryNormalizeSha256Hex(string? rawHash, out string normalizedHash)
    {
        normalizedHash = string.Empty;
        if (rawHash is null || rawHash.Length != RefreshToken.Sha256HexLength)
        {
            return false;
        }

        foreach (char character in rawHash)
        {
            if (!char.IsAsciiHexDigit(character))
            {
                return false;
            }
        }

        normalizedHash = rawHash.ToLowerInvariant();
        return true;
    }
}

public sealed class CountryFeatureFlags : ValueObject
{
    public const int IsoCountryCodeLength = 2;

    private CountryFeatureFlags(
        string countryCode,
        bool socialEnabled,
        bool freerollsEnabled,
        bool realMoneyEnabled,
        DateTimeOffset updatedAtUtc)
    {
        CountryCode = countryCode;
        SocialEnabled = socialEnabled;
        FreerollsEnabled = freerollsEnabled;
        RealMoneyEnabled = realMoneyEnabled;
        UpdatedAtUtc = updatedAtUtc;
    }

    public string CountryCode { get; }

    public bool SocialEnabled { get; }

    public bool FreerollsEnabled { get; }

    public bool RealMoneyEnabled { get; }

    public DateTimeOffset UpdatedAtUtc { get; }

    public static Result<CountryFeatureFlags> CreatePhaseOne(
        string countryCode,
        bool socialEnabled,
        bool freerollsEnabled,
        DateTimeOffset updatedAtUtc)
    {
        if (!IdentityValidationRules.TryNormalizeCountryCode(countryCode, out string normalizedCode))
        {
            return Result.Failure<CountryFeatureFlags>(
                new DomainError(IdentityErrorCodes.InvalidCountryCode, "El código de país debe ser ISO-3166 alpha-2."));
        }

        return Result.Success(
            new CountryFeatureFlags(
                normalizedCode,
                socialEnabled,
                freerollsEnabled,
                realMoneyEnabled: false,
                updatedAtUtc));
    }

    public static CountryFeatureFlags Rehydrate(
        string countryCode,
        bool socialEnabled,
        bool freerollsEnabled,
        bool realMoneyEnabled,
        DateTimeOffset updatedAtUtc) =>
        new(countryCode, socialEnabled, freerollsEnabled, realMoneyEnabled, updatedAtUtc);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return CountryCode;
        yield return SocialEnabled;
        yield return FreerollsEnabled;
        yield return RealMoneyEnabled;
    }
}

public sealed class User : AggregateRoot<Guid>
{
    public const int MinimumLegalAgeYears = 18;
    public const int MaxEmailLength = 254;
    public const int MinDisplayNameLength = 3;
    public const int MaxDisplayNameLength = 32;

    private User(
        Guid id,
        string email,
        string displayName,
        string passwordHash,
        DateOnly birthDate,
        string countryCode,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        Email = email;
        DisplayName = displayName;
        PasswordHash = passwordHash;
        BirthDate = birthDate;
        CountryCode = countryCode;
        KycState = KycStatus.NotStarted;
        IsActive = true;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public string Email { get; }

    public string DisplayName { get; }

    public string PasswordHash { get; }

    public DateOnly BirthDate { get; }

    public string CountryCode { get; }

    public KycStatus KycState { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Result<User> Register(
        string email,
        string displayName,
        string passwordHash,
        DateOnly birthDate,
        string countryCode,
        DateTimeOffset registeredAtUtc)
    {
        if (!IdentityValidationRules.TryNormalizeEmail(email, out string normalizedEmail))
        {
            return Result.Failure<User>(
                new DomainError(IdentityErrorCodes.InvalidEmail, "El correo electrónico no tiene un formato válido."));
        }

        if (!IdentityValidationRules.TryNormalizeDisplayName(displayName, out string normalizedDisplayName))
        {
            return Result.Failure<User>(
                new DomainError(IdentityErrorCodes.InvalidDisplayName, "El nombre visible debe tener entre 3 y 32 caracteres."));
        }

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            return Result.Failure<User>(
                new DomainError(IdentityErrorCodes.InvalidPasswordHash, "El hash de contraseña es obligatorio."));
        }

        if (!IdentityValidationRules.TryNormalizeCountryCode(countryCode, out string normalizedCountryCode))
        {
            return Result.Failure<User>(
                new DomainError(IdentityErrorCodes.InvalidCountryCode, "El código de país debe ser ISO-3166 alpha-2."));
        }

        DateOnly registrationUtcDate = DateOnly.FromDateTime(registeredAtUtc.UtcDateTime);
        DateOnly latestAdultBirthDate = registrationUtcDate.AddYears(-MinimumLegalAgeYears);
        if (birthDate > latestAdultBirthDate)
        {
            return Result.Failure<User>(
                new DomainError(IdentityErrorCodes.UnderageNotAllowed, "Solo se permite el registro a mayores de 18 años."));
        }

        return Result.Success(
            new User(
                EntityId.NewUuidV7(),
                normalizedEmail,
                normalizedDisplayName,
                passwordHash,
                birthDate,
                normalizedCountryCode,
                registeredAtUtc));
    }

    public static User Rehydrate(
        Guid id,
        string email,
        string displayName,
        string passwordHash,
        DateOnly birthDate,
        string countryCode,
        KycStatus kycState,
        bool isActive,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        var user = new User(id, email, displayName, passwordHash, birthDate, countryCode, createdAtUtc)
        {
            KycState = kycState,
            IsActive = isActive,
            UpdatedAtUtc = updatedAtUtc
        };
        return user;
    }
}

public sealed class RefreshToken : Entity<Guid>
{
    public const int Sha256HexLength = 64;

    private RefreshToken(
        Guid id,
        Guid userId,
        Guid tokenFamilyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        string createdIp,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        UserId = userId;
        TokenFamilyId = tokenFamilyId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
        CreatedIp = createdIp;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid UserId { get; }

    public Guid TokenFamilyId { get; }

    public string TokenHash { get; }

    public DateTimeOffset ExpiresAtUtc { get; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    public string CreatedIp { get; }

    public DateTimeOffset CreatedAtUtc { get; }

    public bool IsActive(DateTimeOffset nowUtc) =>
        RevokedAtUtc is null && nowUtc < ExpiresAtUtc;

    public static Result<RefreshToken> Issue(
        Guid userId,
        Guid tokenFamilyId,
        string tokenSha256Hex,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc,
        string createdIp)
    {
        if (userId == Guid.Empty)
        {
            return Result.Failure<RefreshToken>(
                new DomainError(IdentityErrorCodes.InvalidUserId, "El identificador de usuario es obligatorio."));
        }

        if (tokenFamilyId == Guid.Empty)
        {
            return Result.Failure<RefreshToken>(
                new DomainError(IdentityErrorCodes.InvalidTokenFamilyId, "El identificador de familia de token es obligatorio."));
        }

        if (!IdentityValidationRules.TryNormalizeSha256Hex(tokenSha256Hex, out string normalizedHash))
        {
            return Result.Failure<RefreshToken>(
                new DomainError(IdentityErrorCodes.InvalidTokenHash, "El hash del token debe ser SHA-256 hexadecimal de 64 caracteres."));
        }

        if (expiresAtUtc <= createdAtUtc)
        {
            return Result.Failure<RefreshToken>(
                new DomainError(IdentityErrorCodes.InvalidTokenExpiry, "La expiración del token debe ser posterior a su emisión."));
        }

        if (string.IsNullOrWhiteSpace(createdIp))
        {
            return Result.Failure<RefreshToken>(
                new DomainError(IdentityErrorCodes.InvalidCreatedIp, "La dirección IP de emisión es obligatoria."));
        }

        return Result.Success(
            new RefreshToken(
                EntityId.NewUuidV7(),
                userId,
                tokenFamilyId,
                normalizedHash,
                expiresAtUtc,
                createdIp.Trim(),
                createdAtUtc));
    }

    public Result<RefreshToken> Rotate(
        string nextTokenSha256Hex,
        DateTimeOffset rotatedAtUtc,
        DateTimeOffset nextExpiresAtUtc,
        string createdIp)
    {
        if (RevokedAtUtc is not null)
        {
            return Result.Failure<RefreshToken>(
                new DomainError(IdentityErrorCodes.TokenAlreadyRevoked, "El refresh token ya fue revocado."));
        }

        if (rotatedAtUtc >= ExpiresAtUtc)
        {
            return Result.Failure<RefreshToken>(
                new DomainError(IdentityErrorCodes.TokenExpired, "El refresh token ha expirado."));
        }

        Result<RefreshToken> nextTokenResult = Issue(
            UserId,
            TokenFamilyId,
            nextTokenSha256Hex,
            rotatedAtUtc,
            nextExpiresAtUtc,
            createdIp);

        if (nextTokenResult.IsFailure)
        {
            return nextTokenResult;
        }

        RevokedAtUtc = rotatedAtUtc;
        ReplacedByTokenId = nextTokenResult.Value.Id;
        return nextTokenResult;
    }

    public static RefreshToken Rehydrate(
        Guid id,
        Guid userId,
        Guid tokenFamilyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        DateTimeOffset? revokedAtUtc,
        Guid? replacedByTokenId,
        string createdIp,
        DateTimeOffset createdAtUtc)
    {
        var token = new RefreshToken(id, userId, tokenFamilyId, tokenHash, expiresAtUtc, createdIp, createdAtUtc)
        {
            RevokedAtUtc = revokedAtUtc,
            ReplacedByTokenId = replacedByTokenId
        };
        return token;
    }
}
