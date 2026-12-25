using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Core.Contracts.V1;
using Microsoft.AspNetCore.Http;
using Core.Gaming.Contracts;
using Xunit;

namespace WebApi.Gateway.Tests;

public sealed class PokerInternalEndpointsTests
{
    private const string TestTicketKey = "EPHEMERAL_GAMELIFT_TICKET_KEY_32_BYTES_012345";

    [Fact]
    public async Task SignedInternalEndpoints_MoveEscrowThroughBuyInSettleAndCashOutIdempotently()
    {
        using var factory = new AuthGatewayFactory();
        using HttpClient anon = factory.CreateClient();
        AuthSessionResponse player1 = await RegisterAsync(anon, "poker1@alrcompany.do", "PokerOne");
        AuthSessionResponse player2 = await RegisterAsync(anon, "poker2@alrcompany.do", "PokerTwo");
        using HttpClient client1 = factory.CreateClient();
        using HttpClient client2 = factory.CreateClient();
        client1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", player1.AccessToken);
        client2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", player2.AccessToken);

        Guid tableId = Guid.CreateVersion7();
        string buyIn1 = JsonSerializer.Serialize(new { playerId = player1.UserId, amountChips = 1000, idempotencyKey = "buyin-p1" });
        string buyIn2 = JsonSerializer.Serialize(new { playerId = player2.UserId, amountChips = 1000, idempotencyKey = "buyin-p2" });
        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "buy-in", buyIn1, TestTicketKey)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "buy-in", buyIn2, TestTicketKey)).StatusCode);

        WalletBalancesResponse balances1 = (await client1.GetFromJsonAsync<WalletBalancesResponse>("/api/v1/wallet/balances"))!;
        Assert.Equal(9000L, balances1.PlayChipsAvailable);
        Assert.Equal(1000L, balances1.PlayChipsInPlayEscrow);

        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "buy-in", buyIn1, TestTicketKey)).StatusCode);
        balances1 = (await client1.GetFromJsonAsync<WalletBalancesResponse>("/api/v1/wallet/balances"))!;
        Assert.Equal(9000L, balances1.PlayChipsAvailable);
        Assert.Equal(1000L, balances1.PlayChipsInPlayEscrow);

        string settle = JsonSerializer.Serialize(new
        {
            handNumber = 1,
            netDeltas = new[]
            {
                new { playerId = player1.UserId, deltaChips = -25L },
                new { playerId = player2.UserId, deltaChips = 25L },
            },
            idempotencyKey = "settle-hand-1",
        });
        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "settle", settle, TestTicketKey)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "settle", settle, TestTicketKey)).StatusCode);
        balances1 = (await client1.GetFromJsonAsync<WalletBalancesResponse>("/api/v1/wallet/balances"))!;
        WalletBalancesResponse balances2 = (await client2.GetFromJsonAsync<WalletBalancesResponse>("/api/v1/wallet/balances"))!;
        Assert.Equal(975L, balances1.PlayChipsInPlayEscrow);
        Assert.Equal(1025L, balances2.PlayChipsInPlayEscrow);

        string cashOut1 = JsonSerializer.Serialize(new { playerId = player1.UserId, amountChips = 975, idempotencyKey = "cashout-p1" });
        string cashOut2 = JsonSerializer.Serialize(new { playerId = player2.UserId, amountChips = 1025, idempotencyKey = "cashout-p2" });
        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "cash-out", cashOut1, TestTicketKey)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "cash-out", cashOut1, TestTicketKey)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendSignedAsync(anon, tableId, "cash-out", cashOut2, TestTicketKey)).StatusCode);

        balances1 = (await client1.GetFromJsonAsync<WalletBalancesResponse>("/api/v1/wallet/balances"))!;
        balances2 = (await client2.GetFromJsonAsync<WalletBalancesResponse>("/api/v1/wallet/balances"))!;
        Assert.Equal(9975L, balances1.PlayChipsAvailable);
        Assert.Equal(0L, balances1.PlayChipsInPlayEscrow);
        Assert.Equal(10025L, balances2.PlayChipsAvailable);
        Assert.Equal(0L, balances2.PlayChipsInPlayEscrow);
    }

    [Fact]
    public async Task SignedInternalEndpoints_RejectInvalidSignatureAndInvalidSettlement()
    {
        using var factory = new AuthGatewayFactory();
        using HttpClient anon = factory.CreateClient();
        AuthSessionResponse player1 = await RegisterAsync(anon, "pokerbad1@alrcompany.do", "PokerBadOne");
        AuthSessionResponse player2 = await RegisterAsync(anon, "pokerbad2@alrcompany.do", "PokerBadTwo");
        Guid tableId = Guid.CreateVersion7();

        string buyIn = JsonSerializer.Serialize(new { playerId = player1.UserId, amountChips = 1000, idempotencyKey = "bad-buyin" });
        HttpResponseMessage unauthorized = await SendSignedAsync(anon, tableId, "buy-in", buyIn, "WRONG_KEY_0123456789_0123456789");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        ApiErrorResponse? error = await unauthorized.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("INVALID_INTERNAL_SIGNATURE", error?.Code);

        string duplicatePlayers = JsonSerializer.Serialize(new
        {
            handNumber = 1,
            netDeltas = new[]
            {
                new { playerId = player1.UserId, deltaChips = 10L },
                new { playerId = player1.UserId, deltaChips = -10L },
            },
            idempotencyKey = "dup-players",
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await SendSignedAsync(anon, tableId, "settle", duplicatePlayers, TestTicketKey)).StatusCode);

        string unbalanced = JsonSerializer.Serialize(new
        {
            handNumber = 1,
            netDeltas = new[] { new { playerId = player1.UserId, deltaChips = 10L } },
            idempotencyKey = "unbalanced",
        });
        HttpResponseMessage unbalancedResponse = await SendSignedAsync(anon, tableId, "settle", unbalanced, TestTicketKey);
        Assert.Equal(HttpStatusCode.BadRequest, unbalancedResponse.StatusCode);
        ApiErrorResponse? unbalancedError = await unbalancedResponse.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("UNBALANCED_SETTLEMENT", unbalancedError?.Code);

        string overdraw = JsonSerializer.Serialize(new { playerId = player2.UserId, amountChips = 500, idempotencyKey = "overdraw" });
        Assert.Equal(HttpStatusCode.BadRequest, (await SendSignedAsync(anon, tableId, "cash-out", overdraw, TestTicketKey)).StatusCode);
    }

    private static async Task<AuthSessionResponse> RegisterAsync(HttpClient client, string email, string displayName)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest(email, "Sup3r#Pass!", displayName, new DateOnly(1992, 6, 15), "DO"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AuthSessionResponse? session = await response.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(session);
        return session;
    }

    private static async Task<HttpResponseMessage> SendSignedAsync(
        HttpClient client,
        Guid tableId,
        string action,
        string body,
        string signingKey)
    {
        string path = $"/internal/poker/tables/{tableId:D}/{action}";
        string timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        string signature = InternalRequestSigner.ComputeSignature(signingKey, timestamp, HttpMethods.Post, path, body);
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(InternalRequestSigner.TimestampHeader, timestamp);
        request.Headers.Add(InternalRequestSigner.SignatureHeader, signature);
        return await client.SendAsync(request);
    }
}
