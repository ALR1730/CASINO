using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Core.Contracts.V1;
using Core.Gaming.Contracts;
using Xunit;

namespace WebApi.Gateway.Tests;

public sealed class GameLiftSessionEndpointsTests : IDisposable
{
    private const string SessionsPath = "/api/v1/gamelift/sessions";
    private readonly AuthGatewayFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task TcDt01PostSessionWithoutAuthorizationReturns401WithCorrelationAndError()
    {
        using var client = _factory.CreateClient();
        var payload = new CreateGameSessionTicketRequest(Guid.CreateVersion7(), GameSessionModes.SpikeEcho);
        using var response = await client.PostAsJsonAsync(SessionsPath, payload);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Correlation-Id"));
        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.NotNull(error);
        Assert.False(string.IsNullOrWhiteSpace(error.Code));
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.NotEqual(Guid.Empty, error.CorrelationId);
    }

    [Fact]
    public async Task TcBva01PostSessionWithEmptyTableIdReturns400InvalidTableId()
    {
        using var client = _factory.CreateClient();
        await AuthenticateAdultPlayerAsync(client);
        var payload = new CreateGameSessionTicketRequest(Guid.Empty, GameSessionModes.SpikeEcho);
        using var response = await client.PostAsJsonAsync(SessionsPath, payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal(GameSessionErrorCodes.InvalidTableId, error.Code);
    }

    [Fact]
    public async Task TcEp01PostSessionWithInvalidGameModeReturns400InvalidGameMode()
    {
        using var client = _factory.CreateClient();
        await AuthenticateAdultPlayerAsync(client);
        var payload = new CreateGameSessionTicketRequest(Guid.CreateVersion7(), "INVALID_MODE");
        using var response = await client.PostAsJsonAsync(SessionsPath, payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal(GameSessionErrorCodes.InvalidGameMode, error.Code);
    }

    [Fact]
    public async Task TcSmk01PostSessionWithValidSpikeEchoReturns200AndConnectionTicket()
    {
        using var client = _factory.CreateClient();
        await AuthenticateAdultPlayerAsync(client);
        var tableId = Guid.CreateVersion7();
        var payload = new CreateGameSessionTicketRequest(tableId, GameSessionModes.SpikeEcho);
        using var response = await client.PostAsJsonAsync(SessionsPath, payload);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GameLiftConnectionResponse>();
        Assert.NotNull(body);
        Assert.Equal(ContractConstants.RealtimeProtocolVersion, body.ProtocolVersion);
        Assert.Equal("wss://ws-staging.alrpoker.test/ws/game", body.WebSocketEndpoint);
        Assert.Equal(tableId, body.TableId);
        Assert.False(string.IsNullOrWhiteSpace(body.PlayerSessionId));
        Assert.True(body.TicketExpiresAtUtc > DateTimeOffset.UtcNow);
    }

    private static async Task AuthenticateAdultPlayerAsync(HttpClient client)
    {
        var email = $"spike.{Guid.NewGuid():N}@alrpoker.test";
        var register = new RegisterUserRequest(email, "Str0ng!Poker2026", "SpikePlayer", new DateOnly(1995, 5, 15), "DO");
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", register);
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(session);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
    }
}
