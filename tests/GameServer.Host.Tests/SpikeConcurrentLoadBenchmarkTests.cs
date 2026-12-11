using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;
using Core.Contracts.V1;
using Xunit;
using Xunit.Abstractions;

namespace GameServer.Host.Tests;

public sealed class SpikeConcurrentLoadBenchmarkTests(ITestOutputHelper output)
{
    private const int ConcurrentClients = 20;
    private const int PingsPerClient = 25;
    private const int SimulatedBackgroundTables = 150;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task TwentyConcurrentClients_OverMultiTableContainer_SustainsP95Under100Ms()
    {
        await using RunningGameServerHost host = await RunningGameServerHost.StartAsync(SimulatedBackgroundTables);
        Guid[] liveTables = Enumerable.Range(0, 5).Select(_ => Guid.CreateVersion7()).ToArray();
        string[] tickets = Enumerable.Range(0, ConcurrentClients)
            .Select(index => host.IssueTicket(liveTables[index % liveTables.Length]))
            .ToArray();

        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<double[]>[] clientTasks = tickets
            .Select((ticket, clientIdx) => RunClientSessionAsync(host.WebSocketUri, ticket, clientIdx, barrier.Task))
            .ToArray();

        barrier.SetResult();
        double[][] allLatencies = await Task.WhenAll(clientTasks);
        double[] sortedMs = allLatencies.SelectMany(x => x).OrderBy(x => x).ToArray();

        Assert.Equal(ConcurrentClients * PingsPerClient, sortedMs.Length);
        double p50 = Percentile(sortedMs, 0.50);
        double p95 = Percentile(sortedMs, 0.95);
        double p99 = Percentile(sortedMs, 0.99);
        double max = sortedMs[^1];
        double managedMb = GC.GetTotalMemory(forceFullCollection: false) / (1024.0 * 1024.0);

        output.WriteLine($"SPIKE_METRICS clients={ConcurrentClients} frames={sortedMs.Length} tables={SimulatedBackgroundTables + liveTables.Length} p50={p50:F2}ms p95={p95:F2}ms p99={p99:F2}ms max={max:F2}ms mem={managedMb:F2}MB");
        Assert.True(p95 < ContractConstants.SpikeTargetP95LatencyMs, $"p95 ({p95:F2} ms) superó el límite de {ContractConstants.SpikeTargetP95LatencyMs} ms.");
    }

    private static async Task<double[]> RunClientSessionAsync(Uri wsUri, string ticket, int clientIdx, Task startSignal)
    {
        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader(SpikeWebSocketEndpoints.TicketHeaderName, ticket);
        await ws.ConnectAsync(wsUri, CancellationToken.None);
        await startSignal;

        var rtts = new double[PingsPerClient];
        byte[] rxBuffer = new byte[1024];

        for (int seq = 1; seq <= PingsPerClient; seq++)
        {
            long clientUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long expectedSeq = (clientIdx * 1000L) + seq;
            byte[] tx = JsonSerializer.SerializeToUtf8Bytes(new SpikePingCommand(expectedSeq, clientUnixMs), JsonOptions);

            long t0 = Stopwatch.GetTimestamp();
            await ws.SendAsync(tx, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
            ValueWebSocketReceiveResult rx = await ws.ReceiveAsync(rxBuffer.AsMemory(), CancellationToken.None);
            double elapsedMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;

            SpikePongEvent? pong = JsonSerializer.Deserialize<SpikePongEvent>(rxBuffer.AsSpan(0, rx.Count), JsonOptions);
            Assert.NotNull(pong);
            Assert.Equal(expectedSeq, pong.SequenceNumber);
            Assert.Equal(clientUnixMs, pong.ClientTimestampUnixMs);
            Assert.True(pong.ActiveTablesInProcess >= SimulatedBackgroundTables + 1);
            rtts[seq - 1] = elapsedMs;
        }

        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "benchmark-complete", CancellationToken.None);
        return rtts;
    }

    private static double Percentile(double[] sorted, double quantile)
    {
        int index = (int)Math.Ceiling(quantile * sorted.Length) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
    }
}
