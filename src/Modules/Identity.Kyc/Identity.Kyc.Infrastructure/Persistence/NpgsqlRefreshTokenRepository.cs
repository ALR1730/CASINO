using Core.Infrastructure.Persistence;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;
using Npgsql;
using NpgsqlTypes;

namespace Identity.Kyc.Infrastructure.Persistence;

public sealed class NpgsqlRefreshTokenRepository(PostgresSession session) : IRefreshTokenRepository
{
    private const string SelectColumns = """
        id, user_id, token_family_id, token_hash, expires_at, revoked_at,
        replaced_by_token_id, created_ip::text, created_at
        """;

    public async Task<RefreshToken?> FindByHashAsync(
        string tokenSha256Hex,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            $"SELECT {SelectColumns} FROM refresh_tokens WHERE token_hash = @token_hash LIMIT 1",
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("token_hash", tokenSha256Hex.Trim().ToLowerInvariant());

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? MapToken(reader) : null;
    }

    public async Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO refresh_tokens (
                id, user_id, token_family_id, token_hash, expires_at, revoked_at,
                replaced_by_token_id, created_ip, created_at)
            VALUES (
                @id, @user_id, @token_family_id, @token_hash, @expires_at, @revoked_at,
                @replaced_by_token_id, CAST(@created_ip AS inet), @created_at)
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("id", refreshToken.Id);
        command.Parameters.AddWithValue("user_id", refreshToken.UserId);
        command.Parameters.AddWithValue("token_family_id", refreshToken.TokenFamilyId);
        command.Parameters.AddWithValue("token_hash", refreshToken.TokenHash);
        command.Parameters.AddWithValue("expires_at", refreshToken.ExpiresAtUtc);
        command.Parameters.Add(new NpgsqlParameter("revoked_at", NpgsqlDbType.TimestampTz)
        {
            Value = refreshToken.RevokedAtUtc.HasValue ? refreshToken.RevokedAtUtc.Value : DBNull.Value
        });
        command.Parameters.Add(new NpgsqlParameter("replaced_by_token_id", NpgsqlDbType.Uuid)
        {
            Value = refreshToken.ReplacedByTokenId.HasValue ? refreshToken.ReplacedByTokenId.Value : DBNull.Value
        });
        command.Parameters.AddWithValue("created_ip", refreshToken.CreatedIp);
        command.Parameters.AddWithValue("created_at", refreshToken.CreatedAtUtc);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE refresh_tokens
               SET revoked_at = @revoked_at,
                   replaced_by_token_id = @replaced_by_token_id
             WHERE id = @id
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.Add(new NpgsqlParameter("revoked_at", NpgsqlDbType.TimestampTz)
        {
            Value = refreshToken.RevokedAtUtc.HasValue ? refreshToken.RevokedAtUtc.Value : DBNull.Value
        });
        command.Parameters.Add(new NpgsqlParameter("replaced_by_token_id", NpgsqlDbType.Uuid)
        {
            Value = refreshToken.ReplacedByTokenId.HasValue ? refreshToken.ReplacedByTokenId.Value : DBNull.Value
        });
        command.Parameters.AddWithValue("id", refreshToken.Id);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RefreshToken>> ListByFamilyIdAsync(
        Guid tokenFamilyId,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            $"SELECT {SelectColumns} FROM refresh_tokens WHERE token_family_id = @token_family_id ORDER BY created_at",
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("token_family_id", tokenFamilyId);

        var tokens = new List<RefreshToken>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            tokens.Add(MapToken(reader));
        }

        return tokens;
    }

    public async Task RevokeFamilyAsync(
        Guid tokenFamilyId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            UPDATE refresh_tokens
               SET revoked_at = @revoked_at
             WHERE token_family_id = @token_family_id
               AND revoked_at IS NULL
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("revoked_at", revokedAtUtc);
        command.Parameters.AddWithValue("token_family_id", tokenFamilyId);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static RefreshToken MapToken(NpgsqlDataReader reader) => RefreshToken.Rehydrate(
        reader.GetGuid(0),
        reader.GetGuid(1),
        reader.GetGuid(2),
        reader.GetString(3).Trim(),
        reader.GetFieldValue<DateTimeOffset>(4),
        reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5),
        reader.IsDBNull(6) ? null : reader.GetGuid(6),
        reader.GetString(7),
        reader.GetFieldValue<DateTimeOffset>(8));
}
