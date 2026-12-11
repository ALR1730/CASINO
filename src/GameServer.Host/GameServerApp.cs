using System.Text.Json;
using Core.Gaming.Contracts;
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

        WebApplication app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready");
        app.MapSpikeWebSocketEndpoints();
        return app;
    }
}
