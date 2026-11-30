using Core.Domain;
using Xunit;

namespace Identity.Kyc.Domain.Tests;

public sealed class IdentityDomainTests
{
    private const string ValidEmail = "angel.rosario@alrcompany.do";
    private const string ValidDisplayName = "AngelRosario";
    private const string ValidPasswordHash = "$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHQ$aGFzaGhhc2g";
    private const string ValidCountryCode = "DO";
    private const string ValidClientIp = "190.166.42.10";
    private const string RotatedClientIp = "190.166.42.11";
    private const string ValidTokenHashHex = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string NextValidTokenHashHex = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";
    private const string UpperValidTokenHashHex = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";

    private const int ReferenceYear = 2026;
    private const int ReferenceMonth = 5;
    private const int ReferenceDay = 15;
    private const int AdultBirthYear = ReferenceYear - User.MinimumLegalAgeYears;
    private const int ClearlyUnderageYears = 12;
    private const int OneDay = 1;
    private const int EndOfDayHour = 23;
    private const int EndOfDayMinute = 59;
    private const int EndOfDaySecond = 59;
    private const int EarlyMorningHour = 1;
    private const int HalfHourMinute = 30;
    private const int PositiveTimezoneOffsetHours = 3;
    private const int TokenLifetimeDays = 7;
    private const int RotationElapsedHours = 2;
    private const int EmailDomainSuffixLength = 7;
    private const int SingleCharDelta = 1;

    private static readonly DateTimeOffset ReferenceUtcNow =
        new(ReferenceYear, ReferenceMonth, ReferenceDay, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("DO", "DO", true, true)]
    [InlineData("US", "US", true, false)]
    [InlineData(" do ", "DO", false, false)]
    [InlineData("us", "US", true, true)]
    public void CreatePhaseOne_WithValidIsoCountryCodes_NormalizesCodeAndForcesRealMoneyDisabled(
        string rawCountryCode,
        string expectedCountryCode,
        bool socialEnabled,
        bool freerollsEnabled)
    {
        Result<CountryFeatureFlags> result = CountryFeatureFlags.CreatePhaseOne(
            rawCountryCode,
            socialEnabled,
            freerollsEnabled,
            ReferenceUtcNow);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedCountryCode, result.Value.CountryCode);
        Assert.Equal(CountryFeatureFlags.IsoCountryCodeLength, result.Value.CountryCode.Length);
        Assert.Equal(socialEnabled, result.Value.SocialEnabled);
        Assert.Equal(freerollsEnabled, result.Value.FreerollsEnabled);
        Assert.False(result.Value.RealMoneyEnabled);
        Assert.Equal(ReferenceUtcNow, result.Value.UpdatedAtUtc);
    }

    [Fact]
    public void CreatePhaseOne_WithNormalizedEquivalentCountryCodes_SatisfiesValueObjectEquality()
    {
        DateTimeOffset laterTimestamp = ReferenceUtcNow.AddHours(RotationElapsedHours);

        Result<CountryFeatureFlags> first = CountryFeatureFlags.CreatePhaseOne("DO", true, true, ReferenceUtcNow);
        Result<CountryFeatureFlags> second = CountryFeatureFlags.CreatePhaseOne(" do ", true, true, laterTimestamp);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value, second.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("D")]
    [InlineData("DOM")]
    [InlineData("12")]
    [InlineData("D1")]
    [InlineData("$%")]
    [InlineData("ÑÑ")]
    public void CreatePhaseOne_WithInvalidCountryCode_ReturnsInvalidCountryCode(string? invalidCountryCode)
    {
        Result<CountryFeatureFlags> result = CountryFeatureFlags.CreatePhaseOne(
            invalidCountryCode!,
            socialEnabled: true,
            freerollsEnabled: true,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidCountryCode, result.Error.Code);
    }

    [Fact]
    public void UserRegister_WhenCandidateTurnsEighteenTodayInUtc_SucceedsWithUuidV7AndNormalizedEmail()
    {
        var birthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay);

        Result<User> result = User.Register(
            "  Angel.Rosario@ALRCompany.DO  ",
            "  AngelRosario  ",
            ValidPasswordHash,
            birthDate,
            " do ",
            ReferenceUtcNow);

        Assert.True(result.IsSuccess);
        User user = result.Value;
        Assert.True(EntityId.IsValidUuidV7(user.Id));
        Assert.Equal(ValidEmail, user.Email);
        Assert.Equal(ValidDisplayName, user.DisplayName);
        Assert.Equal(ValidPasswordHash, user.PasswordHash);
        Assert.Equal(birthDate, user.BirthDate);
        Assert.Equal(ValidCountryCode, user.CountryCode);
        Assert.Equal(KycStatus.NotStarted, user.KycState);
        Assert.True(user.IsActive);
        Assert.Equal(ReferenceUtcNow, user.CreatedAtUtc);
        Assert.Equal(ReferenceUtcNow, user.UpdatedAtUtc);
    }

    [Fact]
    public void UserRegister_WhenCandidateTurnsEighteenTomorrowInUtc_ReturnsUnderageNotAllowed()
    {
        var registeredAtUtc = new DateTimeOffset(
            ReferenceYear,
            ReferenceMonth,
            ReferenceDay,
            EndOfDayHour,
            EndOfDayMinute,
            EndOfDaySecond,
            TimeSpan.Zero);
        var eighteenthBirthdayTomorrow = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay + OneDay);

        Result<User> result = User.Register(
            ValidEmail,
            ValidDisplayName,
            ValidPasswordHash,
            eighteenthBirthdayTomorrow,
            ValidCountryCode,
            registeredAtUtc);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.UnderageNotAllowed, result.Error.Code);
    }

    [Fact]
    public void UserRegister_WhenLocalOffsetDateIsBirthdayButUtcDateIsDayBefore_ReturnsUnderageNotAllowed()
    {
        var localOffsetRegistration = new DateTimeOffset(
            ReferenceYear,
            ReferenceMonth,
            ReferenceDay + OneDay,
            EarlyMorningHour,
            HalfHourMinute,
            0,
            TimeSpan.FromHours(PositiveTimezoneOffsetHours));
        var birthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay + OneDay);

        Result<User> result = User.Register(
            ValidEmail,
            ValidDisplayName,
            ValidPasswordHash,
            birthDate,
            ValidCountryCode,
            localOffsetRegistration);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.UnderageNotAllowed, result.Error.Code);
    }

    [Fact]
    public void UserRegister_WhenCandidateIsClearlyUnderageOrBornInFuture_ReturnsUnderageNotAllowed()
    {
        var minorBirthDate = new DateOnly(ReferenceYear - ClearlyUnderageYears, ReferenceMonth, ReferenceDay);
        var futureBirthDate = new DateOnly(ReferenceYear + OneDay, ReferenceMonth, ReferenceDay);

        Result<User> minorResult = User.Register(
            ValidEmail,
            ValidDisplayName,
            ValidPasswordHash,
            minorBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Result<User> futureResult = User.Register(
            ValidEmail,
            ValidDisplayName,
            ValidPasswordHash,
            futureBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Assert.True(minorResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.UnderageNotAllowed, minorResult.Error.Code);
        Assert.True(futureResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.UnderageNotAllowed, futureResult.Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("angel.rosario.alrcompany.do")]
    [InlineData("@alrcompany.do")]
    [InlineData("angel.rosario@")]
    public void UserRegister_WithMalformedOrEmptyEmail_ReturnsInvalidEmail(string? invalidEmail)
    {
        var adultBirthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay);

        Result<User> result = User.Register(
            invalidEmail!,
            ValidDisplayName,
            ValidPasswordHash,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidEmail, result.Error.Code);
    }

    [Fact]
    public void UserRegister_AtAndBeyondMaxEmailLength_EnforcesBoundary()
    {
        var adultBirthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay);
        const string domainSuffix = "@alr.do";
        string exactMaxLocalPart = new('a', User.MaxEmailLength - EmailDomainSuffixLength);
        string tooLongLocalPart = new('a', User.MaxEmailLength - EmailDomainSuffixLength + SingleCharDelta);

        Result<User> validBoundaryResult = User.Register(
            exactMaxLocalPart + domainSuffix,
            ValidDisplayName,
            ValidPasswordHash,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Result<User> exceededBoundaryResult = User.Register(
            tooLongLocalPart + domainSuffix,
            ValidDisplayName,
            ValidPasswordHash,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Assert.True(validBoundaryResult.IsSuccess);
        Assert.True(exceededBoundaryResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidEmail, exceededBoundaryResult.Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData("  ab  ")]
    public void UserRegister_WithTooShortOrEmptyDisplayName_ReturnsInvalidDisplayName(string? invalidDisplayName)
    {
        var adultBirthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay);

        Result<User> result = User.Register(
            ValidEmail,
            invalidDisplayName!,
            ValidPasswordHash,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidDisplayName, result.Error.Code);
    }

    [Fact]
    public void UserRegister_DisplayNameLengthBoundaries_AcceptsMinAndMaxAndRejectsOverflow()
    {
        var adultBirthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay);
        string minDisplayName = new('A', User.MinDisplayNameLength);
        string maxDisplayName = new('B', User.MaxDisplayNameLength);
        string overflowDisplayName = new('C', User.MaxDisplayNameLength + SingleCharDelta);

        Result<User> minResult = User.Register(
            ValidEmail,
            minDisplayName,
            ValidPasswordHash,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Result<User> maxResult = User.Register(
            ValidEmail,
            maxDisplayName,
            ValidPasswordHash,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Result<User> overflowResult = User.Register(
            ValidEmail,
            overflowDisplayName,
            ValidPasswordHash,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Assert.True(minResult.IsSuccess);
        Assert.True(maxResult.IsSuccess);
        Assert.True(overflowResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidDisplayName, overflowResult.Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UserRegister_WithEmptyPasswordHash_ReturnsInvalidPasswordHash(string? invalidPasswordHash)
    {
        var adultBirthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay);

        Result<User> result = User.Register(
            ValidEmail,
            ValidDisplayName,
            invalidPasswordHash!,
            adultBirthDate,
            ValidCountryCode,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidPasswordHash, result.Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("D")]
    [InlineData("DOM")]
    [InlineData("12")]
    [InlineData("D$")]
    public void UserRegister_WithInvalidCountryCode_ReturnsInvalidCountryCode(string? invalidCountryCode)
    {
        var adultBirthDate = new DateOnly(AdultBirthYear, ReferenceMonth, ReferenceDay);

        Result<User> result = User.Register(
            ValidEmail,
            ValidDisplayName,
            ValidPasswordHash,
            adultBirthDate,
            invalidCountryCode!,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidCountryCode, result.Error.Code);
    }

    [Theory]
    [InlineData(ValidTokenHashHex)]
    [InlineData(UpperValidTokenHashHex)]
    public void RefreshTokenIssue_WithValidSha256Hex_CreatesActiveTokenWithUuidV7(string tokenSha256Hex)
    {
        Guid userId = EntityId.NewUuidV7();
        Guid familyId = EntityId.NewUuidV7();
        DateTimeOffset expiresAtUtc = ReferenceUtcNow.AddDays(TokenLifetimeDays);

        Result<RefreshToken> result = RefreshToken.Issue(
            userId,
            familyId,
            tokenSha256Hex,
            ReferenceUtcNow,
            expiresAtUtc,
            ValidClientIp);

        Assert.True(result.IsSuccess);
        RefreshToken token = result.Value;
        Assert.True(EntityId.IsValidUuidV7(token.Id));
        Assert.Equal(userId, token.UserId);
        Assert.Equal(familyId, token.TokenFamilyId);
        Assert.Equal(RefreshToken.Sha256HexLength, token.TokenHash.Length);
        Assert.Equal(expiresAtUtc, token.ExpiresAtUtc);
        Assert.Null(token.RevokedAtUtc);
        Assert.Null(token.ReplacedByTokenId);
        Assert.True(token.IsActive(ReferenceUtcNow));
        Assert.False(token.IsActive(expiresAtUtc));
    }

    [Fact]
    public void RefreshTokenIssue_WithMalformedOrWrongLengthHash_ReturnsInvalidTokenHash()
    {
        Guid userId = EntityId.NewUuidV7();
        Guid familyId = EntityId.NewUuidV7();
        DateTimeOffset expiresAtUtc = ReferenceUtcNow.AddDays(TokenLifetimeDays);

        string tooShortHash = new('a', RefreshToken.Sha256HexLength - SingleCharDelta);
        string tooLongHash = new('a', RefreshToken.Sha256HexLength + SingleCharDelta);
        string nonHexHash = new string('a', RefreshToken.Sha256HexLength - SingleCharDelta) + "g";

        string?[] invalidHashes = [null, string.Empty, "   ", tooShortHash, tooLongHash, nonHexHash];

        foreach (string? candidate in invalidHashes)
        {
            Result<RefreshToken> result = RefreshToken.Issue(
                userId,
                familyId,
                candidate!,
                ReferenceUtcNow,
                expiresAtUtc,
                ValidClientIp);

            Assert.True(result.IsFailure);
            Assert.Equal(IdentityErrorCodes.InvalidTokenHash, result.Error.Code);
        }
    }

    [Fact]
    public void RefreshTokenIssue_WhenExpiresAtIsNotGreaterThanCreatedAt_ReturnsInvalidTokenExpiry()
    {
        Guid userId = EntityId.NewUuidV7();
        Guid familyId = EntityId.NewUuidV7();
        DateTimeOffset earlierUtc = ReferenceUtcNow.AddHours(-RotationElapsedHours);

        Result<RefreshToken> sameTimestampResult = RefreshToken.Issue(
            userId,
            familyId,
            ValidTokenHashHex,
            ReferenceUtcNow,
            ReferenceUtcNow,
            ValidClientIp);

        Result<RefreshToken> pastTimestampResult = RefreshToken.Issue(
            userId,
            familyId,
            ValidTokenHashHex,
            ReferenceUtcNow,
            earlierUtc,
            ValidClientIp);

        Assert.True(sameTimestampResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidTokenExpiry, sameTimestampResult.Error.Code);
        Assert.True(pastTimestampResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidTokenExpiry, pastTimestampResult.Error.Code);
    }

    [Fact]
    public void RefreshTokenIssue_WithEmptyUserIdFamilyIdOrCreatedIp_ReturnsExpectedValidationError()
    {
        Guid validUserId = EntityId.NewUuidV7();
        Guid validFamilyId = EntityId.NewUuidV7();
        DateTimeOffset expiresAtUtc = ReferenceUtcNow.AddDays(TokenLifetimeDays);

        Result<RefreshToken> emptyUserResult = RefreshToken.Issue(
            Guid.Empty,
            validFamilyId,
            ValidTokenHashHex,
            ReferenceUtcNow,
            expiresAtUtc,
            ValidClientIp);

        Result<RefreshToken> emptyFamilyResult = RefreshToken.Issue(
            validUserId,
            Guid.Empty,
            ValidTokenHashHex,
            ReferenceUtcNow,
            expiresAtUtc,
            ValidClientIp);

        Result<RefreshToken> emptyIpResult = RefreshToken.Issue(
            validUserId,
            validFamilyId,
            ValidTokenHashHex,
            ReferenceUtcNow,
            expiresAtUtc,
            "   ");

        Assert.True(emptyUserResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidUserId, emptyUserResult.Error.Code);
        Assert.True(emptyFamilyResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidTokenFamilyId, emptyFamilyResult.Error.Code);
        Assert.True(emptyIpResult.IsFailure);
        Assert.Equal(IdentityErrorCodes.InvalidCreatedIp, emptyIpResult.Error.Code);
    }

    [Fact]
    public void RefreshTokenRotate_WhenActive_RevokesOriginalPreservesFamilyAndBlocksReuse()
    {
        Guid userId = EntityId.NewUuidV7();
        Guid familyId = EntityId.NewUuidV7();
        DateTimeOffset initialExpiresAt = ReferenceUtcNow.AddDays(TokenLifetimeDays);
        DateTimeOffset rotatedAtUtc = ReferenceUtcNow.AddHours(RotationElapsedHours);
        DateTimeOffset nextExpiresAt = rotatedAtUtc.AddDays(TokenLifetimeDays);

        RefreshToken originalToken = RefreshToken.Issue(
            userId,
            familyId,
            ValidTokenHashHex,
            ReferenceUtcNow,
            initialExpiresAt,
            ValidClientIp).Value;

        Result<RefreshToken> rotationResult = originalToken.Rotate(
            NextValidTokenHashHex,
            rotatedAtUtc,
            nextExpiresAt,
            RotatedClientIp);

        Assert.True(rotationResult.IsSuccess);
        RefreshToken replacementToken = rotationResult.Value;

        Assert.True(EntityId.IsValidUuidV7(replacementToken.Id));
        Assert.NotEqual(originalToken.Id, replacementToken.Id);
        Assert.Equal(userId, replacementToken.UserId);
        Assert.Equal(familyId, replacementToken.TokenFamilyId);
        Assert.Equal(rotatedAtUtc, originalToken.RevokedAtUtc);
        Assert.Equal(replacementToken.Id, originalToken.ReplacedByTokenId);
        Assert.False(originalToken.IsActive(rotatedAtUtc));
        Assert.True(replacementToken.IsActive(rotatedAtUtc));

        Result<RefreshToken> reuseAttempt = originalToken.Rotate(
            UpperValidTokenHashHex,
            rotatedAtUtc,
            nextExpiresAt,
            RotatedClientIp);

        Assert.True(reuseAttempt.IsFailure);
        Assert.Equal(IdentityErrorCodes.TokenAlreadyRevoked, reuseAttempt.Error.Code);
    }

    [Fact]
    public void RefreshTokenRotate_WhenExpired_ReturnsTokenExpired()
    {
        Guid userId = EntityId.NewUuidV7();
        Guid familyId = EntityId.NewUuidV7();
        DateTimeOffset expiresAtUtc = ReferenceUtcNow.AddDays(TokenLifetimeDays);
        DateTimeOffset afterExpiryUtc = expiresAtUtc.AddHours(RotationElapsedHours);
        DateTimeOffset nextExpiresAtUtc = afterExpiryUtc.AddDays(TokenLifetimeDays);

        RefreshToken tokenAtExactExpiry = RefreshToken.Issue(
            userId,
            familyId,
            ValidTokenHashHex,
            ReferenceUtcNow,
            expiresAtUtc,
            ValidClientIp).Value;

        RefreshToken tokenAfterExpiry = RefreshToken.Issue(
            userId,
            familyId,
            ValidTokenHashHex,
            ReferenceUtcNow,
            expiresAtUtc,
            ValidClientIp).Value;

        Result<RefreshToken> exactExpiryRotation = tokenAtExactExpiry.Rotate(
            NextValidTokenHashHex,
            expiresAtUtc,
            nextExpiresAtUtc,
            RotatedClientIp);

        Result<RefreshToken> pastExpiryRotation = tokenAfterExpiry.Rotate(
            NextValidTokenHashHex,
            afterExpiryUtc,
            nextExpiresAtUtc,
            RotatedClientIp);

        Assert.True(exactExpiryRotation.IsFailure);
        Assert.Equal(IdentityErrorCodes.TokenExpired, exactExpiryRotation.Error.Code);
        Assert.True(pastExpiryRotation.IsFailure);
        Assert.Equal(IdentityErrorCodes.TokenExpired, pastExpiryRotation.Error.Code);
    }
}
