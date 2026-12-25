using Core.Infrastructure.Persistence;
using Finance.Ledger.Application;
using Finance.Ledger.Infrastructure.Persistence;
using Identity.Kyc.Application;
using Identity.Kyc.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Platform.Composition.Postgres;

public static class PostgresPersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddPostgresPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        string? connectionString = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Postgres es obligatoria cuando Identity:Persistence=Postgres.");
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(_ => new NpgsqlDataSourceBuilder(connectionString).Build());
        services.AddScoped<PostgresSession>();

        services.AddScoped<IUserRepository, NpgsqlUserRepository>();
        services.AddScoped<ICountryFeatureFlagRepository, NpgsqlCountryFeatureFlagRepository>();
        services.AddScoped<IRefreshTokenRepository, NpgsqlRefreshTokenRepository>();
        services.AddScoped<IIdentityUnitOfWork, NpgsqlIdentityUnitOfWork>();

        services.AddScoped<ILedgerRepository, NpgsqlLedgerRepository>();
        services.AddScoped<WelcomeWalletProvisioningService>();
        services.AddScoped<IWelcomeWalletProvisioner, PostgresWelcomeWalletProvisionerAdapter>();
        services.AddScoped<WalletQueryService>();
        services.AddScoped<TableEscrowService>();

        services.AddHealthChecks().AddCheck<PostgresReadinessHealthCheck>("postgres");
        return services;
    }

    public static async Task ApplyPostgresMigrationsAsync(
        this IServiceProvider services,
        IConfiguration configuration,
        IHostEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        string persistenceMode = configuration["Identity:Persistence"] ?? "Postgres";
        if (!string.Equals(persistenceMode, "Postgres", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        bool autoMigrate = configuration.GetValue<bool?>("Database:AutoMigrate") ?? true;
        if (!autoMigrate)
        {
            return;
        }

        string migrationsDirectory = ResolveMigrationsDirectory(configuration, environment);
        NpgsqlDataSource dataSource = services.GetRequiredService<NpgsqlDataSource>();
        await PostgresMigrationRunner
            .ApplyAsync(dataSource, migrationsDirectory, cancellationToken)
            .ConfigureAwait(false);
    }

    private static string ResolveMigrationsDirectory(IConfiguration configuration, IHostEnvironment environment)
    {
        string? configuredPath = configuration["Database:MigrationsPath"];
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return Path.Combine(AppContext.BaseDirectory, "migrations");
        }

        return Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);
    }
}

internal sealed class PostgresWelcomeWalletProvisionerAdapter(WelcomeWalletProvisioningService service)
    : IWelcomeWalletProvisioner
{
    public Task<Core.Domain.Result> ProvisionAsync(
        Guid userId,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        service.ProvisionAsync(userId, idempotencyKey, cancellationToken);
}

public sealed class PostgresReadinessHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using NpgsqlConnection connection = await dataSource
                .OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            _ = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy("PostgreSQL respondió correctamente.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL no respondió.", exception);
        }
    }
}
