using Core.Gaming.Contracts;
using Xunit;

namespace WebApi.Gateway.Tests;

public sealed class InternalRequestSignerTests
{
    [Fact]
    public void IsTimestampFresh_RejectsMalformedAndOutOfRangeTimestamps()
    {
        DateTimeOffset now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

        Assert.False(InternalRequestSigner.IsTimestampFresh(null, now));
        Assert.False(InternalRequestSigner.IsTimestampFresh("not-a-number", now));
        Assert.False(InternalRequestSigner.IsTimestampFresh(long.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture), now));
        Assert.False(InternalRequestSigner.IsTimestampFresh(long.MinValue.ToString(System.Globalization.CultureInfo.InvariantCulture), now));
        Assert.True(InternalRequestSigner.IsTimestampFresh(now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), now));
    }
}
