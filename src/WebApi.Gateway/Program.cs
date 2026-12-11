using System.Text.Json;
using Core.Contracts.V1;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using WebApi.Gateway.Composition;
using WebApi.Gateway.Endpoints;
using WebApi.Gateway.Security;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

builder.Services.AddHealthChecks();
builder.Services.AddIdentityGateway(builder.Configuration, builder.Environment);
builder.Services.AddGatewayJwtAndGameLift(builder.Configuration, builder.Environment);

WebApplication app = builder.Build();

const string CorrelationIdHeader = "X-Correlation-Id";

app.Use(async (context, next) =>
{
    string? incomingHeader = context.Request.Headers[CorrelationIdHeader];
    Guid correlationId = Guid.TryParse(incomingHeader, out Guid parsed) && parsed != Guid.Empty
        ? parsed
        : Guid.CreateVersion7();

    context.Items[CorrelationIdHeader] = correlationId;
    context.Response.Headers[CorrelationIdHeader] = correlationId.ToString();

    using (app.Logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
    {
        await next();
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");

app.MapGet("/api/v1/contracts/meta", () => Results.Ok(new
{
    protocolVersion = ContractConstants.RealtimeProtocolVersion,
    minimumLegalAgeYears = ContractConstants.MinimumLegalAgeYears,
    realMoneyEnabledDefault = false
}));

app.MapAuthEndpoints();
app.MapGameLiftEndpoints();

await app.RunAsync();

namespace WebApi.Gateway
{
    public sealed class GatewayMarker;
}
