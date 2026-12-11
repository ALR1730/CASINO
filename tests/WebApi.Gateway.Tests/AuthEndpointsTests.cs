using System.Net;
using System.Net.Http.Json;
using Core.Contracts.V1;
using Xunit;

namespace WebApi.Gateway.Tests;

public sealed class AuthEndpointsTests
{
    [Fact]
    public async Task Register_WhenUnderage_Returns400UnderageNotAllowedWithCorrelationId()
    {
        using var factory = new AuthGatewayFactory();
        using HttpClient client = factory.CreateClient();
        DateOnly underageBirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-17);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("minor@alrcompany.do", "Sup3r#Pass!", "MinorUser", underageBirthDate, "DO"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Correlation-Id"));
        ApiErrorResponse? error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal("UNDERAGE_NOT_ALLOWED", error.Code);
        Assert.NotEqual(Guid.Empty, error.CorrelationId);
    }

    [Fact]
    public async Task RegisterLoginAndRefreshReuse_EnforcesRotationAndFamilyRevocation()
    {
        using var factory = new AuthGatewayFactory();
        using HttpClient client = factory.CreateClient();
        var registerReq = new RegisterUserRequest("adult@alrcompany.do", "Sup3r#Pass!", "AngelPoker", new DateOnly(1992, 6, 15), "DO");

        HttpResponseMessage registerRes = await client.PostAsJsonAsync("/api/v1/auth/register", registerReq);
        Assert.Equal(HttpStatusCode.OK, registerRes.StatusCode);
        AuthSessionResponse? session = await registerRes.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(session);
        Assert.False(session.FeatureFlags.RealMoneyEnabled);
        Assert.False(string.IsNullOrWhiteSpace(session.AccessToken));

        HttpResponseMessage duplicateRes = await client.PostAsJsonAsync("/api/v1/auth/register", registerReq);
        Assert.Equal(HttpStatusCode.Conflict, duplicateRes.StatusCode);

        HttpResponseMessage badLoginRes = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("adult@alrcompany.do", "WrongPass!1"));
        Assert.Equal(HttpStatusCode.Unauthorized, badLoginRes.StatusCode);

        HttpResponseMessage rotateRes = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(session.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, rotateRes.StatusCode);
        AuthSessionResponse? rotated = await rotateRes.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(rotated);
        Assert.NotEqual(session.RefreshToken, rotated.RefreshToken);

        HttpResponseMessage reuseOldRes = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(session.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseOldRes.StatusCode);
        ApiErrorResponse? reuseError = await reuseOldRes.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("REFRESH_TOKEN_REUSE_DETECTED", reuseError?.Code);

        HttpResponseMessage revokedSiblingRes = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, revokedSiblingRes.StatusCode);
    }
}
