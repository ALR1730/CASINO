using System.Text;
using System.Text.Json;
using Core.Contracts.V1;
using Core.Domain;
using Core.Gaming.Contracts;
using Finance.Ledger.Application;

namespace WebApi.Gateway.Endpoints;

internal static class PokerInternalEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapPokerInternalEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/internal/poker/tables/{tableId:guid}/buy-in", async (
            Guid tableId,
            TableEscrowService escrowService,
            IConfiguration configuration,
            TimeProvider timeProvider,
            HttpContext context,
            CancellationToken ct) =>
        {
            string? body = await ReadAndVerifyAsync(context, configuration, timeProvider, ct).ConfigureAwait(false);
            if (body is null)
            {
                return ToError(context, StatusCodes.Status401Unauthorized, "INVALID_INTERNAL_SIGNATURE", "Firma interna inválida o expirada.");
            }

            PokerBuyInRequest? request = Deserialize<PokerBuyInRequest>(body);
            if (request is null)
            {
                return ToError(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "El cuerpo de la solicitud es obligatorio.");
            }

            Result result = await escrowService
                .BuyInAsync(tableId, request.PlayerId, request.AmountChips, request.IdempotencyKey ?? string.Empty, ct)
                .ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(new { status = "OK" })
                : ToDomainError(context, result.Error);
        });

        app.MapPost("/internal/poker/tables/{tableId:guid}/cash-out", async (
            Guid tableId,
            TableEscrowService escrowService,
            IConfiguration configuration,
            TimeProvider timeProvider,
            HttpContext context,
            CancellationToken ct) =>
        {
            string? body = await ReadAndVerifyAsync(context, configuration, timeProvider, ct).ConfigureAwait(false);
            if (body is null)
            {
                return ToError(context, StatusCodes.Status401Unauthorized, "INVALID_INTERNAL_SIGNATURE", "Firma interna inválida o expirada.");
            }

            PokerCashOutRequest? request = Deserialize<PokerCashOutRequest>(body);
            if (request is null)
            {
                return ToError(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "El cuerpo de la solicitud es obligatorio.");
            }

            Result result = await escrowService
                .CashOutAsync(tableId, request.PlayerId, request.AmountChips, request.IdempotencyKey ?? string.Empty, ct)
                .ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(new { status = "OK" })
                : ToDomainError(context, result.Error);
        });

        app.MapPost("/internal/poker/tables/{tableId:guid}/settle", async (
            Guid tableId,
            TableEscrowService escrowService,
            IConfiguration configuration,
            TimeProvider timeProvider,
            HttpContext context,
            CancellationToken ct) =>
        {
            string? body = await ReadAndVerifyAsync(context, configuration, timeProvider, ct).ConfigureAwait(false);
            if (body is null)
            {
                return ToError(context, StatusCodes.Status401Unauthorized, "INVALID_INTERNAL_SIGNATURE", "Firma interna inválida o expirada.");
            }

            PokerSettleRequest? request = Deserialize<PokerSettleRequest>(body);
            if (request is null)
            {
                return ToError(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "El cuerpo de la solicitud es obligatorio.");
            }

            var netDeltas = new Dictionary<Guid, long>();
            foreach (PokerNetDeltaItem item in request.NetDeltas ?? [])
            {
                if (!netDeltas.TryAdd(item.PlayerId, item.DeltaChips))
                {
                    return ToError(context, StatusCodes.Status400BadRequest, TableEscrowErrorCodes.InvalidSettlement, "La liquidación contiene jugadores duplicados.");
                }
            }

            Result result = await escrowService
                .SettleHandAsync(tableId, request.HandNumber, netDeltas, request.IdempotencyKey ?? string.Empty, ct)
                .ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(new { status = "OK" })
                : ToDomainError(context, result.Error);
        });

        return app;
    }

    private static async Task<string?> ReadAndVerifyAsync(
        HttpContext context,
        IConfiguration configuration,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        string body = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
        string signingKey = configuration["GameLift:TicketSigningKey"] ?? string.Empty;
        string? timestamp = context.Request.Headers[InternalRequestSigner.TimestampHeader].FirstOrDefault();
        string? signature = context.Request.Headers[InternalRequestSigner.SignatureHeader].FirstOrDefault();
        string path = context.Request.Path.Value ?? string.Empty;

        bool fresh = InternalRequestSigner.IsTimestampFresh(timestamp, timeProvider.GetUtcNow());
        bool valid = fresh && InternalRequestSigner.VerifySignature(
            signingKey,
            timestamp ?? string.Empty,
            HttpMethods.Post,
            path,
            body,
            signature);
        return valid ? body : null;
    }

    private static T? Deserialize<T>(string body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IResult ToDomainError(HttpContext context, DomainError error) =>
        ToError(context, StatusCodes.Status400BadRequest, error.Code, error.Message);

    private static IResult ToError(HttpContext context, int statusCode, string code, string message)
    {
        Guid correlationId = context.Items["X-Correlation-Id"] is Guid existing ? existing : Guid.Empty;
        return Results.Json(new ApiErrorResponse(code, message, correlationId), statusCode: statusCode);
    }
}

internal sealed record PokerBuyInRequest(Guid PlayerId, long AmountChips, string? IdempotencyKey);

internal sealed record PokerCashOutRequest(Guid PlayerId, long AmountChips, string? IdempotencyKey);

internal sealed record PokerNetDeltaItem(Guid PlayerId, long DeltaChips);

internal sealed record PokerSettleRequest(
    long HandNumber,
    IReadOnlyList<PokerNetDeltaItem>? NetDeltas,
    string? IdempotencyKey);
