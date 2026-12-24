using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Core.Contracts.V1;
using Xunit;

namespace WebApi.Gateway.Tests;

public sealed class WalletEndpointsTests
{
    [Fact]
    public async Task WalletEndpoints_ShowWelcomeBonusAndRejectAnonymousRequests()
    {
        using var factory = new AuthGatewayFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage anonymous = await client.GetAsync("/api/v1/wallet/balances");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        ApiErrorResponse? anonymousError = await anonymous.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("UNAUTHORIZED", anonymousError?.Code);

        var registerRequest = new RegisterUserRequest(
            "wallet@alrcompany.do", "Sup3r#Pass!", "WalletUser", new DateOnly(1992, 6, 15), "DO");
        HttpResponseMessage registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);
        AuthSessionResponse? session = await registerResponse.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(session);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

        WalletBalancesResponse? balances = await client.GetFromJsonAsync<WalletBalancesResponse>("/api/v1/wallet/balances");
        Assert.NotNull(balances);
        Assert.Equal(session.UserId, balances.UserId);
        Assert.Equal(10_000L, balances.PlayChipsAvailable);
        Assert.Equal(0L, balances.PlayChipsInPlayEscrow);
        Assert.Equal(0L, balances.PromoPrizeUsdCentsAvailable);
        Assert.Equal(0L, balances.PromoPrizeUsdCentsPendingAudit);
        Assert.False(balances.RealTokensEnabled);

        PagedWalletHistoryResponse? history = await client
            .GetFromJsonAsync<PagedWalletHistoryResponse>("/api/v1/wallet/transactions");
        Assert.NotNull(history);
        LedgerMovementItemDto movement = Assert.Single(history.Items);
        Assert.Equal("WELCOME_BONUS_CHIPS", movement.TransactionType);
        Assert.Equal("PLAY_CHIPS", movement.CurrencyDomain);
        Assert.Equal("CREDIT", movement.Direction);
        Assert.Equal(10_000L, movement.AmountMinorUnits);
        Assert.Null(history.NextCursor);
    }

    [Fact]
    public async Task WalletTransactions_WhenCursorOrLimitInvalid_Returns400()
    {
        using var factory = new AuthGatewayFactory();
        using HttpClient client = factory.CreateClient();
        var registerRequest = new RegisterUserRequest(
            "pagination@alrcompany.do", "Sup3r#Pass!", "PagedUser", new DateOnly(1992, 6, 15), "DO");
        HttpResponseMessage registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);
        AuthSessionResponse? session = await registerResponse.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(session);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

        HttpResponseMessage badCursorResponse = await client.GetAsync("/api/v1/wallet/transactions?cursor=not-a-guid");
        Assert.Equal(HttpStatusCode.BadRequest, badCursorResponse.StatusCode);
        ApiErrorResponse? badCursor = await badCursorResponse.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("INVALID_CURSOR", badCursor?.Code);

        HttpResponseMessage badLimitResponse = await client.GetAsync("/api/v1/wallet/transactions?limit=0");
        Assert.Equal(HttpStatusCode.BadRequest, badLimitResponse.StatusCode);
        ApiErrorResponse? badLimit = await badLimitResponse.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("INVALID_PAGINATION", badLimit?.Code);
    }
}
