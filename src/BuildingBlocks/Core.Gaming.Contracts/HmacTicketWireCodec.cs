using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Core.Gaming.Contracts;

internal static class HmacTicketWireCodec
{
    private const string TicketPrefix = "psess1.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string Encode(GameSessionTicketClaims claims, byte[] signingKeyBytes)
    {
        byte[] payloadBytes = JsonSerializer.SerializeToUtf8Bytes(claims, JsonOptions);
        string payloadPart = Base64Url.EncodeToString(payloadBytes);
        byte[] mac = HMACSHA256.HashData(signingKeyBytes, Encoding.ASCII.GetBytes(payloadPart));
        return $"{TicketPrefix}{payloadPart}.{Base64Url.EncodeToString(mac)}";
    }

    public static bool TryDecode(string? playerSessionId, byte[] signingKeyBytes, out GameSessionTicketClaims? claims)
    {
        claims = null;
        if (string.IsNullOrWhiteSpace(playerSessionId) || !playerSessionId.StartsWith(TicketPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        string body = playerSessionId[TicketPrefix.Length..];
        int dotIndex = body.IndexOf('.', StringComparison.Ordinal);
        if (dotIndex <= 0 || dotIndex >= body.Length - 1)
        {
            return false;
        }

        string payloadPart = body[..dotIndex];
        string sigPart = body[(dotIndex + 1)..];
        try
        {
            byte[] actualSig = Base64Url.DecodeFromChars(sigPart);
            byte[] expectedSig = HMACSHA256.HashData(signingKeyBytes, Encoding.ASCII.GetBytes(payloadPart));
            if (!CryptographicOperations.FixedTimeEquals(actualSig, expectedSig))
            {
                return false;
            }

            byte[] payloadBytes = Base64Url.DecodeFromChars(payloadPart);
            claims = JsonSerializer.Deserialize<GameSessionTicketClaims>(payloadBytes, JsonOptions);
            return claims is not null && claims.SessionId != Guid.Empty && claims.PlayerId != Guid.Empty &&
                   claims.TableId != Guid.Empty && GameSessionModes.IsSupported(claims.GameMode);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return false;
        }
    }
}
