using Core.Domain;
using Xunit;

namespace Identity.Kyc.Application.Tests;

public sealed class RefreshFailureTests
{
    [Fact]
    public async Task RefreshAsync_WhenTokenIsUnknown_ReturnsRefreshTokenInvalid()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.SeedAdultUser();
        var command = new RefreshSessionCommand("raw-refresh-token-unknown-999", AuthTestData.ClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RefreshAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.RefreshTokenInvalid, result.Error.Code);
        Assert.Empty(harness.RefreshTokens.RevokeFamilyCalls);
        Assert.Empty(harness.AccessTokens.IssuedUsers);
    }

    [Fact]
    public async Task RefreshAsync_WhenTokenIsEmpty_ReturnsRefreshTokenInvalid()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        harness.SeedAdultUser();

        Result<AuthSessionResult> result = await harness.CreateService().RefreshAsync(
            new RefreshSessionCommand(string.Empty, AuthTestData.ClientIp));

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.RefreshTokenInvalid, result.Error.Code);
        Assert.Empty(harness.AccessTokens.IssuedUsers);
    }
}
