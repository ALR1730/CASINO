using Core.Infrastructure.Persistence;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;
using Npgsql;

namespace Identity.Kyc.Infrastructure.Persistence;

public sealed class NpgsqlCountryFeatureFlagRepository(PostgresSession session) : ICountryFeatureFlagRepository
{
    public async Task<CountryFeatureFlags?> FindByCountryCodeAsync(
        string countryCode,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT country_code, social_enabled, freerolls_enabled, real_money_enabled, updated_at
              FROM country_feature_flags
             WHERE UPPER(TRIM(country_code)) = UPPER(@country_code)
             LIMIT 1
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("country_code", countryCode.Trim());

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return CountryFeatureFlags.Rehydrate(
            reader.GetString(0).Trim(),
            reader.GetBoolean(1),
            reader.GetBoolean(2),
            reader.GetBoolean(3),
            reader.GetFieldValue<DateTimeOffset>(4));
    }
}
