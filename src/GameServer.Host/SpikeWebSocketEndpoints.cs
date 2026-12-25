using System.Net.WebSockets;
using Core.Contracts.V1;
using Core.Domain;
using Core.Gaming.Contracts;
using Games.Poker.Application;

namespace GameServer.Host;

internal static class SpikeWebSocketEndpoints
{
    public const string TicketHeaderName = "X-Player-Session-Id";
    public const string TicketQueryParam = "playerSessionId";

    public static IEndpointRouteBuilder MapSpikeWebSocketEndpoints(this IEndpointRouteBuilder app)
    {
        app.Map("/ws/game", async (
            HttpContext context,
            IGameSessionTicketVerifier ticketVerifier,
            SpikeTableRegistry registry,
            GameServerWorker worker,
            PokerRoomManager pokerRooms,
            PokerConnectionRegistry pokerConnections) =>
        {
            string? rawTicket = context.Request.Headers[TicketHeaderName].FirstOrDefault()
                ?? context.Request.Query[TicketQueryParam].FirstOrDefault();

            Result<GameSessionTicketClaims> verified = ticketVerifier.Verify(rawTicket);
            if (verified.IsFailure)
            {
                return ToError(context, StatusCodes.Status401Unauthorized, verified.Error.Code, verified.Error.Message);
            }

            if (!context.WebSockets.IsWebSocketRequest)
            {
                return ToError(context, StatusCodes.Status400BadRequest, "WEBSOCKET_REQUIRED", "Se requiere actualizaci��n WebSocket.");
            }

            if (!registry.TryRedeemTicket(verified.Value))
            {
                return ToError(
                    context,
                    StatusCodes.Status401Unauthorized,
                    GameSessionErrorCodes.TicketAlreadyUsed,
                    "El ticket de sesi��n ya fue utilizado.");
            }

            using IDisposable lease = registry.OpenSession(verified.Value);
            using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
            if (!string.Equals(verified.Value.GameMode, GameSessionModes.SpikeEcho, StringComparison.Ordinal))
            {
                await PokerWebSocketHandler.RunAsync(
                    socket,
                    verified.Value,
                    pokerRooms,
                    pokerConnections,
                    context.RequestAborted);
                return Results.Empty;
            }

            await SpikeWebSocketHandler.RunEchoLoopAsync(socket, worker, registry, context.RequestAborted);
            return Results.Empty;
        });

        return app;
    }

    private static IResult ToError(HttpContext context, int statusCode, string code, string message)
    {
        Guid correlationId = context.Items["X-Correlation-Id"] is Guid id ? id : Guid.CreateVersion7();
        return Results.Json(new ApiErrorResponse(code, message, correlationId), statusCode: statusCode);
    }
}
