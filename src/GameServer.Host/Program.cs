using GameServer.Host;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<GameServerWorker>();

IHost host = builder.Build();
await host.RunAsync();
