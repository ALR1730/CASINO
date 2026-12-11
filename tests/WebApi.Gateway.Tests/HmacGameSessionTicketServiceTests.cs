using Core.Domain;
using Core.Gaming.Contracts;
using Xunit;

namespace WebApi.Gateway.Tests;

public sealed class HmacGameSessionTicketServiceTests
{
    private const string ValidKey = "UNIT_TEST_HMAC_SIGNING_KEY_32_CHARS_MINIMUM";
    private const string Endpoint = "wss://ws.alrpoker.test/ws/game";

    [Fact]
    public void IssueAndVerify_WhenValid_RoundTripsClaims()
    {
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var service = new HmacGameSessionTicketService(ValidKey, Endpoint, clock);
        Guid playerId = Guid.CreateVersion7();
        Guid tableId = Guid.CreateVersion7();

        Result<IssuedGameSessionTicket> issued = service.Issue(playerId, tableId, GameSessionModes.SpikeEcho);
        Assert.True(issued.IsSuccess);

        Result<GameSessionTicketClaims> verified = service.Verify(issued.Value.PlayerSessionId);
        Assert.True(verified.IsSuccess);
        Assert.Equal(playerId, verified.Value.PlayerId);
        Assert.Equal(tableId, verified.Value.TableId);
        Assert.Equal(GameSessionModes.SpikeEcho, verified.Value.GameMode);
    }

    [Fact]
    public void Verify_WhenTamperedOrWrongKey_ReturnsTicketInvalid()
    {
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var issuer = new HmacGameSessionTicketService(ValidKey, Endpoint, clock);
        var wrongVerifier = new HmacGameSessionTicketService("ANOTHER_DIFFERENT_32_CHARS_KEY_999999", Endpoint, clock);

        string ticket = issuer.Issue(Guid.CreateVersion7(), Guid.CreateVersion7(), GameSessionModes.SpikeEcho).Value.PlayerSessionId;

        Assert.Equal(GameSessionErrorCodes.TicketInvalid, wrongVerifier.Verify(ticket).Error.Code);
        Assert.Equal(GameSessionErrorCodes.TicketInvalid, issuer.Verify(ticket + "x").Error.Code);
        Assert.Equal(GameSessionErrorCodes.TicketInvalid, issuer.Verify("invalid").Error.Code);
    }

    [Fact]
    public void Verify_WhenExpired_ReturnsTicketExpired()
    {
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
        var service = new HmacGameSessionTicketService(ValidKey, Endpoint, clock, TimeSpan.FromMinutes(1));
        string ticket = service.Issue(Guid.CreateVersion7(), Guid.CreateVersion7(), GameSessionModes.SpikeEcho).Value.PlayerSessionId;

        clock.Advance(TimeSpan.FromMinutes(2));

        Result<GameSessionTicketClaims> verified = service.Verify(ticket);
        Assert.True(verified.IsFailure);
        Assert.Equal(GameSessionErrorCodes.TicketExpired, verified.Error.Code);
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private DateTimeOffset _nowUtc = initialUtc;
        public void Advance(TimeSpan delta) => _nowUtc = _nowUtc.Add(delta);
        public override DateTimeOffset GetUtcNow() => _nowUtc;
    }
}
