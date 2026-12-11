using System.Security.Claims;
using Core.Contracts.V1;
using Core.Domain;
using Core.Gaming.Contracts;

namespace WebApi.Gateway.Endpoints;

internal static class GameLiftEndpoints
{
    public static IEndpointRouteBuilder MapGameLiftEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/v1/gamelift").RequireAuthorization();

        group.MapPost("/sessions", (
            CreateGameSessionTicketRequest? request,
            ClaimsPrincipal principal,
            IGameSessionTicketIssuer ticketIssuer,
            HttpContext context) =>
        {
            string? sub = principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(sub, out Guid playerId) || playerId == Guid.Empty)
            {
                return ToError(context, StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "Token sin sujeto válido.");
            }

            if (request is null)
            {
                return ToError(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "El cuerpo de la solicitud es obligatorio.");
            }

            Result<IssuedGameSessionTicket> issued = ticketIssuer.Issue(playerId, request.TableId, request.GameMode);
            if (issued.IsFailure)
            {
                return ToError(context, StatusCodes.Status400BadRequest, issued.Error.Code, issued.Error.Message);
            }

            IssuedGameSessionTicket ticket = issued.Value;
            return Results.Ok(new GameLiftConnectionResponse(
                ContractConstants.RealtimeProtocolVersion,
                ticket.WebSocketEndpoint,
                ticket.PlayerSessionId,
                ticket.Claims.TableId,
                ticket.Claims.ExpiresAtUtc));
        });

        return app;
    }

    private static IResult ToError(HttpContext context, int statusCode, string code, string message)
    {
        Guid correlationId = context.Items["X-Correlation-Id"] is Guid id ? id : Guid.Empty;
        return Results.Json(new ApiErrorResponse(code, message, correlationId), statusCode: statusCode);
    }
}
