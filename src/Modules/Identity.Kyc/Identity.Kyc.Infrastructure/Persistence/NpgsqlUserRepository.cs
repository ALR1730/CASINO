using Core.Infrastructure.Persistence;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;
using Npgsql;

namespace Identity.Kyc.Infrastructure.Persistence;

public sealed class NpgsqlUserRepository(PostgresSession session) : IUserRepository
{
    private const string SelectColumns = """
        id, email, display_name, password_hash, birth_date, country_code,
        kyc_state::text, is_active, created_at, updated_at
        """;

    public async Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            $"SELECT {SelectColumns} FROM users WHERE LOWER(email) = LOWER(@email) LIMIT 1",
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("email", normalizedEmail.Trim());

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? MapUser(reader) : null;
    }

    public async Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            $"SELECT {SelectColumns} FROM users WHERE id = @id",
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("id", userId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? MapUser(reader) : null;
    }

    public async Task AddAsync(User user, CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO users (
                id, email, display_name, password_hash, birth_date, country_code,
                kyc_state, is_active, created_at, updated_at)
            VALUES (
                @id, @email, @display_name, @password_hash, @birth_date, @country_code,
                CAST(@kyc_state AS kyc_status), @is_active, @created_at, @updated_at)
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("id", user.Id);
        command.Parameters.AddWithValue("email", user.Email);
        command.Parameters.AddWithValue("display_name", user.DisplayName);
        command.Parameters.AddWithValue("password_hash", user.PasswordHash);
        command.Parameters.AddWithValue("birth_date", user.BirthDate);
        command.Parameters.AddWithValue("country_code", user.CountryCode);
        command.Parameters.AddWithValue("kyc_state", IdentitySqlMapping.ToDb(user.KycState));
        command.Parameters.AddWithValue("is_active", user.IsActive);
        command.Parameters.AddWithValue("created_at", user.CreatedAtUtc);
        command.Parameters.AddWithValue("updated_at", user.UpdatedAtUtc);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static User MapUser(NpgsqlDataReader reader) => User.Rehydrate(
        reader.GetGuid(0),
        reader.GetString(1).Trim(),
        reader.GetString(2),
        reader.GetString(3),
        reader.GetFieldValue<DateOnly>(4),
        reader.GetString(5).Trim(),
        IdentitySqlMapping.ParseKycStatus(reader.GetString(6)),
        reader.GetBoolean(7),
        reader.GetFieldValue<DateTimeOffset>(8),
        reader.GetFieldValue<DateTimeOffset>(9));
}
