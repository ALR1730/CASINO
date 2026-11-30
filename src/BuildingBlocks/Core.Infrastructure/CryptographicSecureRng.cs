using System.Security.Cryptography;
using Core.Gaming.Contracts;

namespace Core.Infrastructure.Security;

public static class TelemetryHeaders
{
    public const string CorrelationIdHeader = "X-Correlation-Id";
    public const string IdempotencyKeyHeader = "Idempotency-Key";
}

public sealed class CryptographicSecureRng : ISecureRng
{
    public int NextInt(int minInclusive, int maxExclusive) =>
        RandomNumberGenerator.GetInt32(minInclusive, maxExclusive);
}
