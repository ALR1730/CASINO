using Core.Domain;
using Identity.Kyc.Domain;
using Xunit;

namespace Identity.Kyc.Application.Tests;

public sealed class RegisterSuccessAndRollbackTests
{
    [Fact]
    public async Task RegisterAsync_WhenExactlyEighteenToday_PersistsUser()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.RefreshTokenProtector.Enqueue(AuthTestData.RawRefreshToken);
        DateOnly exactAdultBirthDate = harness.TodayUtc.AddYears(-User.MinimumLegalAgeYears);
        var command = new RegisterUserCommand(
            AuthTestData.Email, AuthTestData.Password, AuthTestData.DisplayName,
            exactAdultBirthDate, AuthTestData.CountryCode, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RegisterAsync(command);

        Assert.True(result.IsSuccess, result.Error.Code);
        Assert.Equal(exactAdultBirthDate, Assert.Single(harness.Users.Users).BirthDate);
    }

    [Fact]
    public async Task RegisterAsync_WhenValidAdult_PersistsUserProvisionsWalletAndIssuesTokens()
    {
        var harness = new AuthTestHarness();
        CountryFeatureFlags flags = harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.RefreshTokenProtector.Enqueue(AuthTestData.RawRefreshToken);
        var command = new RegisterUserCommand(
            "Angel.Rosario@ALRCompany.do", AuthTestData.Password, AuthTestData.DisplayName,
            new DateOnly(1990, 1, 1), AuthTestData.CountryCode, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RegisterAsync(command);

        Assert.True(result.IsSuccess, result.Error.Code);
        User user = Assert.Single(harness.Users.Users);
        Assert.True(EntityId.IsValidUuidV7(user.Id));
        Assert.Equal(AuthTestData.Email, user.Email);
        Assert.Equal("hashed:" + AuthTestData.Password, user.PasswordHash);

        WalletProvisionerCall walletCall = Assert.Single(harness.WalletProvisioner.Calls);
        Assert.Equal($"welcome-bonus:{user.Id}", walletCall.IdempotencyKey);

        RefreshToken storedToken = Assert.Single(harness.RefreshTokens.Tokens);
        Assert.Equal(TestTokens.Sha256Hex(AuthTestData.RawRefreshToken), storedToken.TokenHash);
        Assert.True(storedToken.IsActive(harness.ReferenceNow));

        Assert.Equal(user.Id, result.Value.UserId);
        Assert.Equal(AuthTestData.RawRefreshToken, result.Value.RefreshToken);
        Assert.Equal(flags.SocialEnabled, result.Value.SocialEnabled);
        Assert.False(result.Value.RealMoneyEnabled);
        Assert.Equal(1, Assert.Single(harness.UnitOfWork.Transactions).CommitCount);
    }

    [Fact]
    public async Task RegisterAsync_WhenWalletFails_RollsBackTransactionWithoutIssuingToken()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.RefreshTokenProtector.Enqueue(AuthTestData.RawRefreshToken);
        harness.WalletProvisioner.FailNext("WALLET_UNAVAILABLE", "Billetera no disponible.");
        var command = new RegisterUserCommand(
            AuthTestData.Email, AuthTestData.Password, AuthTestData.DisplayName,
            new DateOnly(1990, 1, 1), AuthTestData.CountryCode, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RegisterAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.WalletProvisioningFailed, result.Error.Code);
        Assert.Empty(harness.AccessTokens.IssuedUsers);
        FakeIdentityTransaction tx = Assert.Single(harness.UnitOfWork.Transactions);
        Assert.Equal(0, tx.CommitCount);
        Assert.Equal(1, tx.RollbackCount);
    }
}
