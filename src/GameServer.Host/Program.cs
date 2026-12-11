using GameServer.Host;

WebApplication app = GameServerApp.Build(args);
await app.RunAsync();

