using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WebApi.Gateway.Tests;

internal sealed class AuthGatewayFactory : WebApplicationFactory<GatewayMarker>
{
    private const string EphemeralTestSigningKey = "EPHEMERAL_TEST_SIGNING_KEY_32_BYTES_MIN_012345";
    private const string EphemeralTicketKey = "EPHEMERAL_GAMELIFT_TICKET_KEY_32_BYTES_012345";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Identity:Persistence", "InMemory");
        builder.UseSetting("Jwt:SigningKey", EphemeralTestSigningKey);
        builder.UseSetting("GameLift:TicketSigningKey", EphemeralTicketKey);
        builder.UseSetting("GameLift:WebSocketEndpoint", "wss://ws-staging.alrpoker.test/ws/game");
    }
}
