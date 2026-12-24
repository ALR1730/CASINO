using Core.Infrastructure.Persistence;
using Finance.Ledger.Application;
using Finance.Ledger.Domain;
using Npgsql;
using NpgsqlTypes;

namespace Finance.Ledger.Infrastructure.Persistence;

public sealed class NpgsqlLedgerRepository(PostgresSession session) : ILedgerRepository
{
    private const string AccountColumns = """
        id, owner_user_id, account_type::text, domain::text, allow_negative,
        cached_balance, version, created_at
        """;

    public async Task<LedgerTransaction?> FindByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        Guid transactionId;
        string storedKey;
        LedgerTransactionType transactionType;
        CurrencyDomain domain;
        Guid? referenceId;
        Guid correlationId;
        DateTimeOffset createdAtUtc;

        await using (var command = new NpgsqlCommand(
            """
            SELECT id, idempotency_key, transaction_type::text, domain::text, reference_id, correlation_id, created_at
              FROM ledger_transactions
             WHERE idempotency_key = @idempotency_key
             LIMIT 1
            """,
            connection,
            session.CurrentTransaction))
        {
            command.Parameters.AddWithValue("idempotency_key", idempotencyKey.Trim());
            await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            transactionId = reader.GetGuid(0);
            storedKey = reader.GetString(1);
            transactionType = LedgerSqlMapping.ParseTransactionType(reader.GetString(2));
            domain = LedgerSqlMapping.ParseCurrencyDomain(reader.GetString(3));
            referenceId = reader.IsDBNull(4) ? null : reader.GetGuid(4);
            correlationId = reader.GetGuid(5);
            createdAtUtc = reader.GetFieldValue<DateTimeOffset>(6);
        }

        var entries = new List<LedgerEntry>();
        await using (var entriesCommand = new NpgsqlCommand(
            """
            SELECT le.id, le.transaction_id, le.account_id, la.domain::text,
                   le.direction::text, le.amount_minor_units, le.created_at
              FROM ledger_entries le
              JOIN ledger_accounts la ON la.id = le.account_id
             WHERE le.transaction_id = @transaction_id
             ORDER BY le.created_at, le.id
            """,
            connection,
            session.CurrentTransaction))
        {
            entriesCommand.Parameters.AddWithValue("transaction_id", transactionId);
            await using NpgsqlDataReader reader = await entriesCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                entries.Add(new LedgerEntry(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetGuid(2),
                    LedgerSqlMapping.ParseCurrencyDomain(reader.GetString(3)),
                    LedgerSqlMapping.ParseDirection(reader.GetString(4)),
                    reader.GetInt64(5),
                    reader.GetFieldValue<DateTimeOffset>(6)));
            }
        }

        return LedgerTransaction.Rehydrate(
            transactionId,
            storedKey,
            transactionType,
            domain,
            referenceId,
            correlationId,
            createdAtUtc,
            entries);
    }

    public Task<LedgerAccount?> FindSystemAccountAsync(
        LedgerAccountType accountType,
        CurrencyDomain domain,
        CancellationToken cancellationToken = default) =>
        FindAccountAsync(
            """
            SELECT {0}
              FROM ledger_accounts
             WHERE owner_user_id IS NULL
               AND account_type = CAST(@account_type AS ledger_account_type)
               AND domain = CAST(@domain AS currency_domain)
             LIMIT 1
            """,
            accountType,
            domain,
            cancellationToken);

    public Task<LedgerAccount?> FindUserAccountAsync(
        Guid ownerUserId,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        CancellationToken cancellationToken = default) =>
        FindAccountAsync(
            """
            SELECT {0}
              FROM ledger_accounts
             WHERE owner_user_id = @owner_user_id
               AND account_type = CAST(@account_type AS ledger_account_type)
               AND domain = CAST(@domain AS currency_domain)
             LIMIT 1
            """,
            accountType,
            domain,
            cancellationToken,
            ownerUserId);

    public async Task<LedgerAccount> EnsureUserAccountAsync(
        LedgerAccount account,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using (var command = new NpgsqlCommand(
            """
            INSERT INTO ledger_accounts (
                id, owner_user_id, account_type, domain, allow_negative, cached_balance, version, created_at)
            VALUES (
                @id, @owner_user_id, CAST(@account_type AS ledger_account_type),
                CAST(@domain AS currency_domain), @allow_negative, @cached_balance, @version, @created_at)
            ON CONFLICT (owner_user_id, account_type, domain) WHERE owner_user_id IS NOT NULL DO NOTHING
            """,
            connection,
            session.CurrentTransaction))
        {
            command.Parameters.AddWithValue("id", account.Id);
            command.Parameters.AddWithValue("owner_user_id", account.OwnerUserId!.Value);
            command.Parameters.AddWithValue("account_type", LedgerSqlMapping.ToDb(account.AccountType));
            command.Parameters.AddWithValue("domain", LedgerSqlMapping.ToDb(account.Domain));
            command.Parameters.AddWithValue("allow_negative", account.AllowNegative);
            command.Parameters.AddWithValue("cached_balance", account.CachedBalance);
            command.Parameters.AddWithValue("version", account.Version);
            command.Parameters.AddWithValue("created_at", account.CreatedAtUtc);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        LedgerAccount? stored = await FindUserAccountAsync(
            account.OwnerUserId!.Value, account.AccountType, account.Domain, cancellationToken).ConfigureAwait(false);
        return stored ?? throw new InvalidOperationException("No se pudo crear ni recuperar la cuenta de billetera del usuario.");
    }

    public async Task AppendTransactionAsync(
        LedgerTransaction transaction,
        IReadOnlyCollection<LedgerAccount> affectedAccounts,
        CancellationToken cancellationToken = default)
    {
        bool ownsTransaction = session.CurrentTransaction is null;
        if (ownsTransaction)
        {
            await session.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await InsertTransactionAsync(connection, transaction, cancellationToken).ConfigureAwait(false);

            foreach (LedgerEntry entry in transaction.Entries)
            {
                await InsertEntryAsync(connection, entry, cancellationToken).ConfigureAwait(false);
            }

            foreach (LedgerAccount account in affectedAccounts)
            {
                await UpdateAccountAsync(connection, account, cancellationToken).ConfigureAwait(false);
            }

            if (ownsTransaction)
            {
                await session.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            if (ownsTransaction)
            {
                await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }
    }

    public async Task<IReadOnlyList<LedgerAccount>> ListUserAccountsAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            $"SELECT {AccountColumns} FROM ledger_accounts WHERE owner_user_id = @owner_user_id ORDER BY created_at, id",
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("owner_user_id", ownerUserId);

        var accounts = new List<LedgerAccount>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            accounts.Add(MapAccount(reader));
        }

        return accounts;
    }

    public async Task<WalletMovementPage> ListUserMovementsAsync(
        Guid ownerUserId,
        int limit,
        Guid? beforeEntryId,
        CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT le.id, le.transaction_id, lt.transaction_type::text, la.domain::text,
                   le.direction::text, le.amount_minor_units, le.created_at
              FROM ledger_entries le
              JOIN ledger_transactions lt ON lt.id = le.transaction_id
              JOIN ledger_accounts la ON la.id = le.account_id
             WHERE la.owner_user_id = @owner_user_id
               AND (
                    CAST(@before_entry_id AS uuid) IS NULL
                    OR (le.created_at, le.id) < (
                        SELECT cursor_entry.created_at, cursor_entry.id
                          FROM ledger_entries cursor_entry
                         WHERE cursor_entry.id = CAST(@before_entry_id AS uuid)
                    )
               )
             ORDER BY le.created_at DESC, le.id DESC
             LIMIT @limit
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("owner_user_id", ownerUserId);
        command.Parameters.Add(new NpgsqlParameter("before_entry_id", NpgsqlDbType.Uuid)
        {
            Value = beforeEntryId.HasValue ? beforeEntryId.Value : DBNull.Value
        });
        command.Parameters.AddWithValue("limit", limit + 1);

        var movements = new List<WalletMovement>(limit + 1);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            movements.Add(new WalletMovement(
                reader.GetGuid(0),
                reader.GetGuid(1),
                LedgerSqlMapping.ParseTransactionType(reader.GetString(2)),
                LedgerSqlMapping.ParseCurrencyDomain(reader.GetString(3)),
                LedgerSqlMapping.ParseDirection(reader.GetString(4)),
                reader.GetInt64(5),
                reader.GetFieldValue<DateTimeOffset>(6)));
        }

        bool hasMore = movements.Count > limit;
        if (hasMore)
        {
            movements.RemoveAt(movements.Count - 1);
        }

        Guid? nextCursor = hasMore ? movements[^1].EntryId : null;
        return new WalletMovementPage(movements, nextCursor);
    }

    private async Task<LedgerAccount?> FindAccountAsync(
        string sqlTemplate,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        CancellationToken cancellationToken,
        Guid? ownerUserId = null)
    {
        NpgsqlConnection connection = await session.GetOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, sqlTemplate, AccountColumns),
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("account_type", LedgerSqlMapping.ToDb(accountType));
        command.Parameters.AddWithValue("domain", LedgerSqlMapping.ToDb(domain));
        if (ownerUserId.HasValue)
        {
            command.Parameters.AddWithValue("owner_user_id", ownerUserId.Value);
        }

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? MapAccount(reader) : null;
    }

    private async Task InsertTransactionAsync(
        NpgsqlConnection connection,
        LedgerTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO ledger_transactions (
                id, idempotency_key, transaction_type, domain, reference_id, correlation_id, created_at)
            VALUES (
                @id, @idempotency_key, CAST(@transaction_type AS ledger_transaction_type),
                CAST(@domain AS currency_domain), @reference_id, @correlation_id, @created_at)
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("id", transaction.Id);
        command.Parameters.AddWithValue("idempotency_key", transaction.IdempotencyKey);
        command.Parameters.AddWithValue("transaction_type", LedgerSqlMapping.ToDb(transaction.TransactionType));
        command.Parameters.AddWithValue("domain", LedgerSqlMapping.ToDb(transaction.Domain));
        command.Parameters.Add(new NpgsqlParameter("reference_id", NpgsqlDbType.Uuid)
        {
            Value = transaction.ReferenceId.HasValue ? transaction.ReferenceId.Value : DBNull.Value
        });
        command.Parameters.AddWithValue("correlation_id", transaction.CorrelationId);
        command.Parameters.AddWithValue("created_at", transaction.CreatedAtUtc);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task InsertEntryAsync(
        NpgsqlConnection connection,
        LedgerEntry entry,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO ledger_entries (
                id, transaction_id, account_id, direction, amount_minor_units, created_at)
            VALUES (
                @id, @transaction_id, @account_id, CAST(@direction AS entry_direction),
                @amount_minor_units, @created_at)
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("id", entry.Id);
        command.Parameters.AddWithValue("transaction_id", entry.TransactionId);
        command.Parameters.AddWithValue("account_id", entry.AccountId);
        command.Parameters.AddWithValue("direction", LedgerSqlMapping.ToDb(entry.Direction));
        command.Parameters.AddWithValue("amount_minor_units", entry.AmountMinorUnits);
        command.Parameters.AddWithValue("created_at", entry.CreatedAtUtc);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task UpdateAccountAsync(
        NpgsqlConnection connection,
        LedgerAccount account,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            UPDATE ledger_accounts
               SET cached_balance = @cached_balance,
                   version = @version
             WHERE id = @id
            """,
            connection,
            session.CurrentTransaction);
        command.Parameters.AddWithValue("cached_balance", account.CachedBalance);
        command.Parameters.AddWithValue("version", account.Version);
        command.Parameters.AddWithValue("id", account.Id);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static LedgerAccount MapAccount(NpgsqlDataReader reader) => LedgerAccount.Rehydrate(
        reader.GetGuid(0),
        reader.IsDBNull(1) ? null : reader.GetGuid(1),
        LedgerSqlMapping.ParseAccountType(reader.GetString(2)),
        LedgerSqlMapping.ParseCurrencyDomain(reader.GetString(3)),
        reader.GetBoolean(4),
        reader.GetInt64(5),
        reader.GetInt64(6),
        reader.GetFieldValue<DateTimeOffset>(7));
}
