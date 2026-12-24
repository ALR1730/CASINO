using Core.Domain;
using Core.Infrastructure.Persistence;
using Finance.Ledger.Application;
using Finance.Ledger.Domain;
using Finance.Ledger.Infrastructure.Persistence;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;
using Identity.Kyc.Infrastructure.Persistence;
using Npgsql;
using Xunit;

namespace Infrastructure.Integration.Tests;

public sealed class PostgresPersistenceIntegrationTests
{
    private const string ConnectionStringEnvironmentVariable = "ALR_TEST_POSTGRES";
    private static readonly Guid SystemChipIssuanceAccountId =
        Guid.Parse("01937800-0000-7000-8000-000000000001");
    private static readonly Guid PlatformRevenueAccountId =
        Guid.Parse("01937800-0000-7000-8000-000000000003");

    [Fact]
    public async Task Migrations_WhenAppliedTwice_SeedCountriesAndRemainIdempotent()
    {
        string? connectionString = GetConnectionStringOrNull();
        if (connectionString is null)
        {
            return;
        }

        await using NpgsqlDataSource dataSource = new NpgsqlDataSourceBuilder(connectionString).Build();
        string migrationsDirectory = Path.Combine(AppContext.BaseDirectory, "migrations");

        await PostgresMigrationRunner.ApplyAsync(dataSource, migrationsDirectory);
        await PostgresMigrationRunner.ApplyAsync(dataSource, migrationsDirectory);

        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync();
        await using (var flagsCommand = new NpgsqlCommand(
            """
            SELECT COUNT(*)
              FROM country_feature_flags
             WHERE country_code IN ('DO', 'US', 'MX')
               AND real_money_enabled = FALSE
            """,
            connection))
        {
            object? count = await flagsCommand.ExecuteScalarAsync();
            Assert.Equal(3L, count is long value ? value : -1L);
        }

        await using (var migrationsCommand = new NpgsqlCommand(
            """
            SELECT COUNT(*)
              FROM schema_migrations
             WHERE filename IN (
                '000_schema_migrations.sql',
                '001_sprint1_identity_and_ledger.sql',
                '002_sprint1_seed_countries.sql')
            """,
            connection))
        {
            object? count = await migrationsCommand.ExecuteScalarAsync();
            Assert.Equal(3L, count is long value ? value : -1L);
        }
    }

    [Fact]
    public async Task Registration_PersistsIdentityAndWelcomeLedgerAndRotatesRefreshToken()
    {
        string? connectionString = GetConnectionStringOrNull();
        if (connectionString is null)
        {
            return;
        }

        await using NpgsqlDataSource dataSource = new NpgsqlDataSourceBuilder(connectionString).Build();
        await PostgresMigrationRunner.ApplyAsync(dataSource, Path.Combine(AppContext.BaseDirectory, "migrations"));

        await using var session = new PostgresSession(dataSource);
        var userRepository = new NpgsqlUserRepository(session);
        var flagRepository = new NpgsqlCountryFeatureFlagRepository(session);
        var refreshTokenRepository = new NpgsqlRefreshTokenRepository(session);
        var ledgerRepository = new NpgsqlLedgerRepository(session);
        var unitOfWork = new NpgsqlIdentityUnitOfWork(session);
        var walletProvisioningService = new WelcomeWalletProvisioningService(ledgerRepository, TimeProvider.System);
        var walletProvisioner = new TestWelcomeWalletProvisionerAdapter(walletProvisioningService);
        var refreshProtector = new TestRefreshTokenProtector();
        var authService = new AuthService(
            userRepository,
            flagRepository,
            refreshTokenRepository,
            new TestPasswordHasher(),
            new TestAccessTokenIssuer(),
            refreshProtector,
            walletProvisioner,
            unitOfWork,
            new FixedTimeProvider(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)));

        string email = $"integration-{Guid.NewGuid():N}@alrcompany.do";
        Result<AuthSessionResult> registration = await authService.RegisterAsync(new RegisterUserCommand(
            email, "Sup3r#Pass!", "Integration", new DateOnly(1990, 1, 1), "DO", "127.0.0.1"));
        Assert.True(registration.IsSuccess, registration.Error.Message);

        Guid userId = registration.Value.UserId;
        string idempotencyKey = $"welcome-bonus:{userId}";

        User? persistedUser = await userRepository.FindByIdAsync(userId);
        Assert.NotNull(persistedUser);
        Assert.Equal(email, persistedUser.Email);

        RefreshToken? persistedRefreshToken = await refreshTokenRepository
            .FindByHashAsync(refreshProtector.HashRawToken(registration.Value.RefreshToken));
        Assert.NotNull(persistedRefreshToken);
        Assert.Equal(userId, persistedRefreshToken.UserId);

        IReadOnlyList<LedgerAccount> accounts = await ledgerRepository.ListUserAccountsAsync(userId);
        LedgerAccount userAccount = Assert.Single(accounts);
        Assert.Equal(LedgerAccountType.UserAvailable, userAccount.AccountType);
        Assert.Equal(CurrencyDomain.PlayChips, userAccount.Domain);
        Assert.Equal(10_000L, userAccount.CachedBalance);

        LedgerTransaction? transaction = await ledgerRepository.FindByIdempotencyKeyAsync(idempotencyKey);
        Assert.NotNull(transaction);
        Assert.Equal(LedgerTransactionType.WelcomeBonusChips, transaction.TransactionType);
        Assert.Equal(2, transaction.Entries.Count);
        long debits = transaction.Entries
            .Where(entry => entry.Direction == EntryDirection.Debit)
            .Sum(entry => entry.AmountMinorUnits);
        long credits = transaction.Entries
            .Where(entry => entry.Direction == EntryDirection.Credit)
            .Sum(entry => entry.AmountMinorUnits);
        Assert.Equal(10_000L, debits);
        Assert.Equal(credits, debits);
        Assert.Contains(transaction.Entries, entry =>
            entry.AccountId == userAccount.Id &&
            entry.Direction == EntryDirection.Credit &&
            entry.AmountMinorUnits == 10_000L);

        var queryService = new WalletQueryService(ledgerRepository);
        WalletBalancesSnapshot balances = await queryService.GetBalancesAsync(userId);
        Assert.Equal(10_000L, balances.PlayChipsAvailable);
        WalletMovementPage movements = await queryService.GetMovementsAsync(userId, null, null);
        WalletMovement movement = Assert.Single(movements.Items);
        Assert.Equal(EntryDirection.Credit, movement.Direction);
        Assert.Equal(10_000L, movement.AmountMinorUnits);
        Assert.Null(movements.NextCursor);

        Result secondProvision = await walletProvisioningService.ProvisionAsync(userId, idempotencyKey);
        Assert.True(secondProvision.IsSuccess, secondProvision.Error.Message);
        WalletBalancesSnapshot balancesAfterRetry = await queryService.GetBalancesAsync(userId);
        Assert.Equal(10_000L, balancesAfterRetry.PlayChipsAvailable);
        WalletMovementPage movementsAfterRetry = await queryService.GetMovementsAsync(userId, null, null);
        Assert.Single(movementsAfterRetry.Items);

        Result<AuthSessionResult> refreshed = await authService.RefreshAsync(
            new RefreshSessionCommand(registration.Value.RefreshToken, "127.0.0.1"));
        Assert.True(refreshed.IsSuccess, refreshed.Error.Message);
        Assert.NotEqual(registration.Value.RefreshToken, refreshed.Value.RefreshToken);
    }

    [Fact]
    public async Task LedgerDatabase_BlocksUnbalancedTransactionsAndMutations()
    {
        string? connectionString = GetConnectionStringOrNull();
        if (connectionString is null)
        {
            return;
        }

        await using NpgsqlDataSource dataSource = new NpgsqlDataSourceBuilder(connectionString).Build();
        await PostgresMigrationRunner.ApplyAsync(dataSource, Path.Combine(AppContext.BaseDirectory, "migrations"));

        Guid unbalancedTransactionId = Guid.NewGuid();
        await using (NpgsqlConnection connection = await dataSource.OpenConnectionAsync())
        {
            await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync();
            await InsertTransactionAsync(
                connection, transaction, unbalancedTransactionId, $"unbalanced-{unbalancedTransactionId:N}");
            await InsertEntryAsync(
                connection, transaction, unbalancedTransactionId, SystemChipIssuanceAccountId, "DEBIT", 1L);

            PostgresException unbalanced = await Assert.ThrowsAsync<PostgresException>(() => transaction.CommitAsync());
            Assert.Contains("Descuadre contable", unbalanced.MessageText, StringComparison.Ordinal);
        }

        Guid balancedTransactionId = Guid.NewGuid();
        Guid balancedEntryId = Guid.NewGuid();
        await using (NpgsqlConnection connection = await dataSource.OpenConnectionAsync())
        {
            await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync();
            await InsertTransactionAsync(
                connection, transaction, balancedTransactionId, $"balanced-{balancedTransactionId:N}");
            await InsertEntryAsync(
                connection, transaction, balancedTransactionId, SystemChipIssuanceAccountId, "DEBIT", 1L);
            await InsertEntryAsync(
                connection, transaction, balancedTransactionId, PlatformRevenueAccountId, "CREDIT", 1L, balancedEntryId);
            await transaction.CommitAsync();
        }

        await using (NpgsqlConnection connection = await dataSource.OpenConnectionAsync())
        {
            await using var update = new NpgsqlCommand(
                "UPDATE ledger_entries SET amount_minor_units = 2 WHERE id = @id",
                connection);
            update.Parameters.AddWithValue("id", balancedEntryId);
            PostgresException immutable = await Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync());
            Assert.Contains("inmutable", immutable.MessageText, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static async Task InsertTransactionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid transactionId,
        string idempotencyKey)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO ledger_transactions (
                id, idempotency_key, transaction_type, domain, reference_id, correlation_id, created_at)
            VALUES (
                @id, @idempotency_key, 'WELCOME_BONUS_CHIPS', 'PLAY_CHIPS', NULL, @correlation_id, NOW())
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("id", transactionId);
        command.Parameters.AddWithValue("idempotency_key", idempotencyKey);
        command.Parameters.AddWithValue("correlation_id", Guid.NewGuid());
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertEntryAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid transactionId,
        Guid accountId,
        string direction,
        long amountMinorUnits,
        Guid? entryId = null)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO ledger_entries (id, transaction_id, account_id, direction, amount_minor_units, created_at)
            VALUES (@id, @transaction_id, @account_id, CAST(@direction AS entry_direction), @amount, NOW())
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("id", entryId ?? Guid.NewGuid());
        command.Parameters.AddWithValue("transaction_id", transactionId);
        command.Parameters.AddWithValue("account_id", accountId);
        command.Parameters.AddWithValue("direction", direction);
        command.Parameters.AddWithValue("amount", amountMinorUnits);
        await command.ExecuteNonQueryAsync();
    }

    private static string? GetConnectionStringOrNull()
    {
        string? connectionString = Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
        return string.IsNullOrWhiteSpace(connectionString) ? null : connectionString;
    }
}
