using System.Text;
using Core.Contracts.V1;
using Core.Gaming.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace WebApi.Gateway.Security;

internal static class JwtAuthenticationExtensions
{
    private const int MinimumSigningKeyLength = 32;

    public static IServiceCollection AddGatewayJwtAndGameLift(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        string? jwtKey = configuration["Jwt:SigningKey"];
        string issuer = configuration["Jwt:Issuer"] ?? "alr-poker-platform";
        string audience = configuration["Jwt:Audience"] ?? "alr-poker-platform-clients";

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                if (!string.IsNullOrWhiteSpace(jwtKey) && jwtKey.Length >= MinimumSigningKeyLength)
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = issuer,
                        ValidateAudience = true,
                        ValidAudience = audience,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromSeconds(30)
                    };
                }

                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        Guid correlationId = context.HttpContext.Items["X-Correlation-Id"] is Guid id ? id : Guid.Empty;
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await context.Response.WriteAsJsonAsync(
                            new ApiErrorResponse("UNAUTHORIZED", "Se requiere autenticación Bearer válida.", correlationId));
                    }
                };
            });

        services.AddAuthorization();

        services.AddSingleton(sp =>
        {
            string? ticketKey = configuration["GameLift:TicketSigningKey"]
                ?? (environment.IsDevelopment() ? configuration["Jwt:SigningKey"] : null);
            string? wsEndpoint = configuration["GameLift:WebSocketEndpoint"]
                ?? (environment.IsDevelopment() ? "ws://127.0.0.1:7777/ws/game" : null);
            return new HmacGameSessionTicketService(
                ticketKey ?? string.Empty,
                wsEndpoint ?? string.Empty,
                sp.GetRequiredService<TimeProvider>());
        });
        services.AddSingleton<IGameSessionTicketIssuer>(sp => sp.GetRequiredService<HmacGameSessionTicketService>());
        services.AddSingleton<IGameSessionTicketVerifier>(sp => sp.GetRequiredService<HmacGameSessionTicketService>());

        return services;
    }
}
