using System.Text.Json;
using Core.Gaming.Contracts;
using Games.Poker.Application;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace GameServer.Host;

public static class GameServerApp
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole();
        configure?.Invoke(builder);

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        });

        builder.Services.AddHealthChecks();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<GameServerWorker>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<GameServerWorker>());

        int simulatedTables = builder.Configuration.GetValue("GameLift:SimulatedBackgroundTables", 0);
        builder.Services.AddSingleton(new SpikeTableRegistry(Math.Max(0, simulatedTables)));

        builder.Services.AddSingleton<IGameSessionTicketVerifier>(sp =>
        {
            string signingKey = builder.Configuration["GameLift:TicketSigningKey"] ?? string.Empty;
            string endpoint = builder.Configuration["GameLift:WebSocketEndpoint"] ?? "ws://127.0.0.1:7777/ws/game";
            return new HmacGameSessionTicketService(signingKey, endpoint, sp.GetRequiredService<TimeProvider>());
        });

        builder.Services.AddSingleton(new PokerTableConfig(
            SmallBlindChips: builder.Configuration.GetValue("Poker:SmallBlindChips", 25L),
            BigBlindChips: builder.Configuration.GetValue("Poker:BigBlindChips", 50L),
            MaxSeats: builder.Configuration.GetValue("Poker:MaxSeats", 9),
            BuyInChips: builder.Configuration.GetValue("Poker:BuyInChips", 1000L),
            TurnTimeout: TimeSpan.FromSeconds(builder.Configuration.GetValue("Poker:TurnTimeoutSeconds", 30))));
        builder.Services.AddSingleton<IPokerDeckFactory, SecurePokerDeckFactory>();
        string ledgerBaseUrl = builder.Configuration["Poker:LedgerBaseUrl"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(ledgerBaseUrl))
        {
            builder.Services.AddSingleton<IPokerLedgerBridge, NoopPokerLedgerBridge>();
        }
        else
        {
            string signingKey = builder.Configuration["GameLift:TicketSigningKey"] ?? string.Empty;
            builder.Services.AddHttpClient("poker-ledger", client => client.Timeout = TimeSpan.FromSeconds(5));
            builder.Services.AddSingleton<IPokerLedgerBridge>(sp => new HttpPokerLedgerBridge(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient("poker-ledger"),
                ledgerBaseUrl,
                signingKey,
                sp.GetRequiredService<TimeProvider>()));
        }

        builder.Services.AddSingleton<PokerRoomManager>();
        builder.Services.AddSingleton<PokerConnectionRegistry>();
        builder.Services.AddHostedService<PokerTableWorker>();

        WebApplication app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready");
        app.MapSpikeWebSocketEndpoints();
        return app;
    }
}
