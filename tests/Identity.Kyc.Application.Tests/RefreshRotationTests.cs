using Core.Domain;
using Identity.Kyc.Domain;
using Xunit;

namespace Identity.Kyc.Application.Tests;

public sealed class RefreshRotationTests
{
    [Fact]
    public async Task RefreshAsync_WhenTokenIsActive_RotatesAndPersistsRevocationViaUnitOfWork()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        User user = harness.SeedAdultUser();
        RefreshToken activeToken = harness.SeedActiveRefreshToken(user, AuthTestData.RawRefreshToken);
        harness.RefreshTokenProtector.Enqueue(AuthTestData.RotatedRawRefreshToken);
        var command = new RefreshSessionCommand(AuthTestData.RawRefreshToken, AuthTestData.RotatedClientIp);

        Result<AuthSessionResult> result = await harness.CreateService().RefreshAsync(command);

        Assert.True(result.IsSuccess, result.Error.Code);
        Assert.Equal(user.Id, result.Value.UserId);
        Assert.Equal(AuthTestData.RotatedRawRefreshToken, result.Value.RefreshToken);
        Assert.Single(harness.AccessTokens.IssuedUsers);

        RefreshToken rotatedToken = Assert.Single(
            harness.RefreshTokens.Tokens,
            token => token.TokenHash == TestTokens.Sha256Hex(AuthTestData.RotatedRawRefreshToken));
        Assert.Equal(activeToken.TokenFamilyId, rotatedToken.TokenFamilyId);
        Assert.Equal(harness.ReferenceNow, activeToken.RevokedAtUtc);
        Assert.Equal(rotatedToken.Id, activeToken.ReplacedByTokenId);
        Assert.Equal(activeToken.Id, Assert.Single(harness.RefreshTokens.UpdatedTokenIds));
        Assert.Equal(1, Assert.Single(harness.UnitOfWork.Transactions).CommitCount);
    }

    [Fact]
    public async Task RefreshAsync_WhenRevokedTokenIsReused_RevokesWholeFamily()
    {
        var harness = new AuthTestHarness();
        harness.SeedSupportedCountry(AuthTestData.CountryCode);
        User user = harness.SeedAdultUser();
        RefreshToken revokedToken = harness.SeedActiveRefreshToken(user, AuthTestData.RawRefreshToken);
        Result<RefreshToken> previousRotation = revokedToken.Rotate(
            TestTokens.Sha256Hex("raw-refresh-token-already-rotated"),
            harness.ReferenceNow.AddMinutes(-4),
            harness.ReferenceNow.AddDays(6),
            AuthTestData.ClientIp);
        Assert.True(previousRotation.IsSuccess, previousRotation.Error.Code);

        Result<AuthSessionResult> result = await harness.CreateService().RefreshAsync(
            new RefreshSessionCommand(AuthTestData.RawRefreshToken, AuthTestData.RotatedClientIp));

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityApplicationErrorCodes.RefreshTokenReuseDetected, result.Error.Code);
        Assert.Equal(revokedToken.TokenFamilyId, Assert.Single(harness.RefreshTokens.RevokeFamilyCalls));
        Assert.Empty(harness.AccessTokens.IssuedUsers);
    }
}
