using Core.Gaming.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GameServer.Host.Tests;

internal sealed class RunningGameServerHost : IAsyncDisposable
{
    public const string TestTicketSigningKey = "EPHEMERAL_GAMESERVER_TEST_TICKET_KEY_32_BYTES";
    private readonly WebApplication _app;
    private readonly HmacGameSessionTicketService _ticketIssuer;

    private RunningGameServerHost(WebApplication app, Uri httpBaseUri, Uri webSocketUri)
    {
        _app = app;
        HttpBaseUri = httpBaseUri;
        WebSocketUri = webSocketUri;
        _ticketIssuer = new HmacGameSessionTicketService(TestTicketSigningKey, webSocketUri.ToString(), TimeProvider.System);
    }

    public Uri HttpBaseUri { get; }

    public Uri WebSocketUri { get; }

    public static async Task<RunningGameServerHost> StartAsync(int simulatedBackgroundTables = 0)
    {
        WebApplication app = GameServerApp.Build([], builder =>
        {
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GameLift:TicketSigningKey"] = TestTicketSigningKey,
                ["GameLift:SimulatedBackgroundTables"] = simulatedBackgroundTables.ToString(System.Globalization.CultureInfo.InvariantCulture)
            });
        });

        await app.StartAsync();
        string address = app.Urls.First();
        var httpUri = new Uri(address);
        var wsUri = new Uri($"ws://{httpUri.Host}:{httpUri.Port}/ws/game");
        return new RunningGameServerHost(app, httpUri, wsUri);
    }

    public string IssueTicket(Guid? tableId = null, Guid? playerId = null, string mode = GameSessionModes.SpikeEcho) =>
        _ticketIssuer.Issue(
            playerId ?? Guid.CreateVersion7(),
            tableId ?? Guid.CreateVersion7(),
            mode).Value.PlayerSessionId;

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
