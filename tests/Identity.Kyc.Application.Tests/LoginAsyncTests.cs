using Core.Domain;
using Identity.Kyc.Domain;
using Xunit;

namespace Identity.Kyc.Application.Tests;

public sealed class LoginAsyncTests
{
    [Fact]
    public async Task LoginAsync_WhenCredentialsAreValid_ReturnsNewSessionForUser()
    {
        var harness = new AuthTestHarness();
        CountryFeatureFlags flags = harness.SeedSupportedCountry(AuthTestData.CountryCode);
        User user = harness.SeedAdultUser();
        harness.RefreshTokenProtector.Enqueue(AuthTestData.RawRefreshToken);
        var command = new LoginCommand("ANGEL.ROSARIO@ALRCOMPANY.DO", AuthTestData.Password, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().LoginAsync(command);

        Assert.True(result.IsSuccess, result.Error.Code);
        Assert.Equal(user.Id, result.Value.UserId);
        Assert.Equal(user.DisplayName, result.Value.DisplayName);
        Assert.Equal(AuthTestData.RawRefreshToken, result.Value.RefreshToken);
        Assert.Equal(harness.AccessTokens.LastIssued.AccessToken, result.Value.AccessToken);
        Assert.Equal(flags.SocialEnabled, result.Value.SocialEnabled);
        Assert.False(result.Value.RealMoneyEnabled);

        RefreshToken storedToken = Assert.Single(harness.RefreshTokens.Tokens);
        Assert.Equal(TestTokens.Sha256Hex(AuthTestData.RawRefreshToken), storedToken.TokenHash);
        Assert.Single(harness.AccessTokens.IssuedUsers);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsWrong_ReturnsInvalidCredentials()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.SeedAdultUser();
        var command = new LoginCommand(AuthTestData.Email, "Wrong#Pass9", AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().LoginAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.InvalidCredentials, result.Error.Code);
        Assert.Empty(harness.RefreshTokens.Tokens);
        Assert.Empty(harness.AccessTokens.IssuedUsers);
    }

    [Fact]
    public async Task LoginAsync_WhenUserDoesNotExist_ReturnsInvalidCredentials()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        var command = new LoginCommand("nadie.existe@alrcompany.do", AuthTestData.Password, AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().LoginAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.InvalidCredentials, result.Error.Code);
        Assert.Empty(harness.RefreshTokens.Tokens);
        Assert.Empty(harness.AccessTokens.IssuedUsers);
    }

    [Fact]
    public async Task LoginAsync_WrongPasswordAndUnknownUser_ReturnIndistinguishableErrors()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.SeedAdultUser();
        AuthService service = harness.CreateService();

        Result<AuthSessionResult> wrongPassword = await service.LoginAsync(
            new LoginCommand(AuthTestData.Email, "Wrong#Pass9", AuthTestData.ClientIp));
        Result<AuthSessionResult> unknownUser = await service.LoginAsync(
            new LoginCommand("nadie.existe@alrcompany.do", AuthTestData.Password, AuthTestData.ClientIp));

        Assert.True(wrongPassword.IsFailure);
        Assert.True(unknownUser.IsFailure);
        Assert.Equal(wrongPassword.Error.Code, unknownUser.Error.Code);
        Assert.Equal(wrongPassword.Error.Message, unknownUser.Error.Message);
    }
}
