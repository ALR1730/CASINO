using Core.Domain;
using Identity.Kyc.Domain;
using Xunit;

namespace Identity.Kyc.Application.Tests;

public sealed class RegisterValidationTests
{
    [Fact]
    public async Task RegisterAsync_WhenUserIsUnderage_ReturnsUnderageWithoutHashingOrSideEffects()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.RefreshTokenProtector.Enqueue(AuthTestData.RawRefreshToken);
        DateOnly underageBirthDate = harness.TodayUtc.AddYears(-User.MinimumLegalAgeYears).AddDays(1);
        var command = new RegisterUserCommand(
            AuthTestData.Email, AuthTestData.Password, AuthTestData.DisplayName,
            underageBirthDate, AuthTestData.CountryCode, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RegisterAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.UnderageNotAllowed, result.Error.Code);
        Assert.Equal(0, harness.PasswordHasher.HashCallCount);
        Assert.Empty(harness.Users.Users);
        Assert.Empty(harness.RefreshTokens.Tokens);
        Assert.Empty(harness.WalletProvisioner.Calls);
        Assert.Empty(harness.AccessTokens.IssuedUsers);
        Assert.DoesNotContain(harness.UnitOfWork.Transactions, tx => tx.CommitCount > 0);
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailAlreadyRegistered_ReturnsConflictWithoutSecondUser()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        User existingUser = harness.SeedAdultUser();
        int initialHashCount = harness.PasswordHasher.HashCallCount;
        var command = new RegisterUserCommand(
            "ANGEL.ROSARIO@ALRCOMPANY.DO", AuthTestData.Password, AuthTestData.DisplayName,
            new DateOnly(1990, 1, 1), AuthTestData.CountryCode, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RegisterAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.EmailAlreadyRegistered, result.Error.Code);
        Assert.Equal(initialHashCount, harness.PasswordHasher.HashCallCount);
        Assert.Equal(existingUser.Id, Assert.Single(harness.Users.Users).Id);
        Assert.Empty(harness.WalletProvisioner.Calls);
        Assert.Empty(harness.RefreshTokens.Tokens);
    }

    [Fact]
    public async Task RegisterAsync_WhenCountryUnsupported_ReturnsCountryNotSupported()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        var command = new RegisterUserCommand(
            AuthTestData.Email, AuthTestData.Password, AuthTestData.DisplayName,
            new DateOnly(1990, 1, 1), AuthTestData.UnsupportedCountryCode, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RegisterAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.CountryNotSupported, result.Error.Code);
        Assert.Equal(0, harness.PasswordHasher.HashCallCount);
        Assert.Empty(harness.Users.Users);
        Assert.Empty(harness.WalletProvisioner.Calls);
    }
}
