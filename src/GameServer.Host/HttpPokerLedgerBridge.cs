using System.Text;
using System.Text.Json;
using Core.Contracts.V1;
using Core.Domain;
using Core.Gaming.Contracts;
using Games.Poker.Application;

namespace GameServer.Host;

internal sealed class HttpPokerLedgerBridge : IPokerLedgerBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _signingKey;
    private readonly TimeProvider _timeProvider;

    public HttpPokerLedgerBridge(HttpClient httpClient, string baseUrl, string signingKey, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _baseUrl = baseUrl.TrimEnd('/');
        _signingKey = signingKey;
        _timeProvider = timeProvider;
    }

    public Task<Result> BuyInAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        PostAsync(
            $"/internal/poker/tables/{tableId:D}/buy-in",
            new PokerLedgerBuyInRequest(playerId, amountChips, idempotencyKey),
            cancellationToken);

    public Task<Result> SettleHandAsync(
        Guid tableId,
        long handNumber,
        IReadOnlyDictionary<Guid, long> netDeltas,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        PostAsync(
            $"/internal/poker/tables/{tableId:D}/settle",
            new PokerLedgerSettleRequest(
                handNumber,
                netDeltas.Select(pair => new PokerLedgerNetDeltaRequest(pair.Key, pair.Value)).ToArray(),
                idempotencyKey),
            cancellationToken);

    public Task<Result> CashOutAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        PostAsync(
            $"/internal/poker/tables/{tableId:D}/cash-out",
            new PokerLedgerCashOutRequest(playerId, amountChips, idempotencyKey),
            cancellationToken);

    private async Task<Result> PostAsync(string path, object payload, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_baseUrl) || string.IsNullOrWhiteSpace(_signingKey))
        {
            return Result.Failure(
                new DomainError("LEDGER_BRIDGE_NOT_CONFIGURED", "El bridge al ledger no está configurado."));
        }

        string body = JsonSerializer.Serialize(payload, JsonOptions);
        string timestamp = InternalRequestSigner.CurrentTimestamp(_timeProvider);
        string signature = InternalRequestSigner.ComputeSignature(_signingKey, timestamp, "POST", path, body);
        using var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl + path);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        request.Headers.TryAddWithoutValidation(InternalRequestSigner.TimestampHeader, timestamp);
        request.Headers.TryAddWithoutValidation(InternalRequestSigner.SignatureHeader, signature);

        try
        {
            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return Result.Success();
            }

            string errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            ApiErrorResponse? apiError = TryDeserializeError(errorBody);
            return Result.Failure(new DomainError(
                apiError?.Code ?? "LEDGER_BRIDGE_ERROR",
                apiError?.Message ?? $"El ledger respondió con estado {(int)response.StatusCode}."));
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            && !cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(
                new DomainError("LEDGER_BRIDGE_UNAVAILABLE", "No se pudo contactar el bridge del ledger."));
        }
    }

    private static ApiErrorResponse? TryDeserializeError(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<ApiErrorResponse>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

internal sealed record PokerLedgerBuyInRequest(Guid PlayerId, long AmountChips, string IdempotencyKey);

internal sealed record PokerLedgerCashOutRequest(Guid PlayerId, long AmountChips, string IdempotencyKey);

internal sealed record PokerLedgerNetDeltaRequest(Guid PlayerId, long DeltaChips);

internal sealed record PokerLedgerSettleRequest(
    long HandNumber,
    IReadOnlyList<PokerLedgerNetDeltaRequest> NetDeltas,
    string IdempotencyKey);
