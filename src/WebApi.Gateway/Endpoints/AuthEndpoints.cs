using Core.Contracts.V1;
using Core.Domain;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;

namespace WebApi.Gateway.Endpoints;

internal static class AuthEndpoints
{
    private const string MissingBodyMessage = "El cuerpo de la solicitud es obligatorio.";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder auth = app.MapGroup("/api/v1/auth");

        auth.MapPost("/register", async (
            RegisterUserRequest? request, AuthService authService, HttpContext context, CancellationToken ct) =>
        {
            if (request is null)
            {
                return ToHttpError(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", MissingBodyMessage);
            }

            Result<AuthSessionResult> result = await authService.RegisterAsync(
                new RegisterUserCommand(
                    request.Email, request.Password, request.DisplayName,
                    request.BirthDate, request.CountryCode, ResolveClientIp(context)),
                ct);
            return ToSessionHttpResult(context, result);
        });

        auth.MapPost("/login", async (
            LoginRequest? request, AuthService authService, HttpContext context, CancellationToken ct) =>
        {
            if (request is null)
            {
                return ToHttpError(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", MissingBodyMessage);
            }

            Result<AuthSessionResult> result = await authService.LoginAsync(
                new LoginCommand(request.Email, request.Password, ResolveClientIp(context)), ct);
            return ToSessionHttpResult(context, result);
        });

        auth.MapPost("/refresh", async (
            RefreshTokenRequest? request, AuthService authService, HttpContext context, CancellationToken ct) =>
        {
            if (request is null)
            {
                return ToHttpError(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", MissingBodyMessage);
            }

            Result<AuthSessionResult> result = await authService.RefreshAsync(
                new RefreshSessionCommand(request.RefreshToken, ResolveClientIp(context)), ct);
            return ToSessionHttpResult(context, result);
        });

        return app;
    }

    private static IResult ToSessionHttpResult(HttpContext context, Result<AuthSessionResult> result) =>
        result.IsSuccess
            ? Results.Ok(ToContract(result.Value))
            : ToHttpError(context, MapStatusCode(result.Error.Code), result.Error.Code, result.Error.Message);

    private static string ResolveClientIp(HttpContext context) =>
        string.IsNullOrWhiteSpace(context.Connection.RemoteIpAddress?.ToString())
            ? "127.0.0.1"
            : context.Connection.RemoteIpAddress.ToString();

    private static int MapStatusCode(string code) => code switch
    {
        IdentityApplicationErrorCodes.EmailAlreadyRegistered => StatusCodes.Status409Conflict,
        IdentityApplicationErrorCodes.InvalidCredentials => StatusCodes.Status401Unauthorized,
        IdentityApplicationErrorCodes.RefreshTokenInvalid => StatusCodes.Status401Unauthorized,
        IdentityApplicationErrorCodes.RefreshTokenReuseDetected => StatusCodes.Status401Unauthorized,
        IdentityErrorCodes.UnderageNotAllowed => StatusCodes.Status400BadRequest,
        IdentityApplicationErrorCodes.CountryNotSupported => StatusCodes.Status400BadRequest,
        IdentityApplicationErrorCodes.WalletProvisioningFailed => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest
    };

    private static IResult ToHttpError(HttpContext context, int statusCode, string code, string message)
    {
        Guid correlationId = context.Items["X-Correlation-Id"] is Guid existing ? existing : Guid.Empty;
        return Results.Json(new ApiErrorResponse(code, message, correlationId), statusCode: statusCode);
    }

    private static AuthSessionResponse ToContract(AuthSessionResult result) => new(
        result.UserId, result.DisplayName, result.CountryCode, result.KycStatus,
        result.AccessToken, result.RefreshToken, result.AccessTokenExpiresAtUtc,
        new FeatureFlagsDto(result.SocialEnabled, result.FreerollsEnabled, result.RealMoneyEnabled));
}
