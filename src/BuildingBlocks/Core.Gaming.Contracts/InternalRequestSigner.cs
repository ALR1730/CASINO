using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Core.Gaming.Contracts;

public static class InternalRequestSigner
{
    public const string TimestampHeader = "X-GameServer-Timestamp";
    public const string SignatureHeader = "X-GameServer-Signature";
    public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    public static string ComputeSignature(string secret, string timestamp, string method, string path, string body)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return string.Empty;
        }

        string payload = $"{timestamp}\n{method.ToUpperInvariant()}\n{path}\n{body}";
        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(payload);
        byte[] hash = HMACSHA256.HashData(keyBytes, payloadBytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool VerifySignature(
        string secret,
        string timestamp,
        string method,
        string path,
        string body,
        string? providedSignature)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(providedSignature))
        {
            return false;
        }

        string expected = ComputeSignature(secret, timestamp, method, path, body);
        byte[] expectedBytes = Encoding.UTF8.GetBytes(expected);
        byte[] providedBytes = Encoding.UTF8.GetBytes(providedSignature.ToLowerInvariant());
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    public static bool IsTimestampFresh(string? timestamp, DateTimeOffset nowUtc, TimeSpan? tolerance = null)
    {
        if (!long.TryParse(timestamp, NumberStyles.Integer, CultureInfo.InvariantCulture, out long unixSeconds))
        {
            return false;
        }

        if (unixSeconds < DateTimeOffset.MinValue.ToUnixTimeSeconds()
            || unixSeconds > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            return false;
        }

        DateTimeOffset requestTime = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        TimeSpan allowed = tolerance ?? DefaultTolerance;
        return (nowUtc - requestTime).Duration() <= allowed;
    }

    public static string CurrentTimestamp(TimeProvider timeProvider) =>
        timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
}
