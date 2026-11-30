using Core.Contracts.V1;

namespace GameServer.Host;

public sealed partial class GameServerWorker : BackgroundService
{
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(30);
    private readonly ILogger<GameServerWorker> _logger;
    private readonly TimeProvider _timeProvider;

    public GameServerWorker(ILogger<GameServerWorker> logger, TimeProvider timeProvider)
    {
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public SpikePongEvent HandleSpikePing(SpikePingCommand command, int activeTablesInProcess)
    {
        ArgumentNullException.ThrowIfNull(command);

        return new SpikePongEvent(
            command.SequenceNumber,
            command.ClientTimestampUnixMs,
            _timeProvider.GetUtcNow().ToUnixTimeMilliseconds(),
            activeTablesInProcess);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogHostStarted(_logger, ContractConstants.RealtimeProtocolVersion);

        using var timer = new PeriodicTimer(HeartbeatInterval, _timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
                LogHostHeartbeat(_logger, nowUtc);
            }
        }
    }

    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "ALR GameServer.Host activo con protocolo realtime v{ProtocolVersion}.")]
    private static partial void LogHostStarted(ILogger logger, string protocolVersion);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Debug,
        Message = "GameServer.Host heartbeat UTC: {TimestampUtc}.")]
    private static partial void LogHostHeartbeat(ILogger logger, DateTimeOffset timestampUtc);
}
