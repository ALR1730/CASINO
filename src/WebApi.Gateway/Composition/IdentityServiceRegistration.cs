using Finance.Ledger.Application;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;
using Platform.Composition.Postgres;
using WebApi.Gateway.Security;

namespace WebApi.Gateway.Composition;

internal static class IdentityServiceRegistration
{
    public static IServiceCollection AddIdentityGateway(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IRefreshTokenProtector, Sha256RefreshTokenProtector>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddScoped<AuthService>();

        string persistenceMode = configuration["Identity:Persistence"] ?? "Postgres";
        if (string.Equals(persistenceMode, "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Identity:Persistence=InMemory solo está permitido en entorno Development.");
            }

            RegisterInMemoryIdentity(services);
        }
        else if (string.Equals(persistenceMode, "Postgres", StringComparison.OrdinalIgnoreCase))
        {
            services.AddPostgresPersistence(configuration);
        }
        else
        {
            throw new InvalidOperationException($"Identity:Persistence '{persistenceMode}' no es soportado.");
        }

        return services;
    }

    private static void RegisterInMemoryIdentity(IServiceCollection services)
    {
        var flags = new InMemoryCountryFeatureFlagRepository();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        flags.Seed(CountryFeatureFlags.CreatePhaseOne("DO", socialEnabled: true, freerollsEnabled: true, now).Value);
        flags.Seed(CountryFeatureFlags.CreatePhaseOne("US", socialEnabled: true, freerollsEnabled: true, now).Value);
        flags.Seed(CountryFeatureFlags.CreatePhaseOne("MX", socialEnabled: true, freerollsEnabled: true, now).Value);

        services.AddSingleton<IUserRepository, InMemoryUserRepository>();
        services.AddSingleton<ICountryFeatureFlagRepository>(flags);
        services.AddSingleton<IRefreshTokenRepository, InMemoryRefreshTokenRepository>();
        services.AddSingleton<IIdentityUnitOfWork, InMemoryIdentityUnitOfWork>();
        services.AddSingleton<ILedgerRepository, InMemoryLedgerRepository>();
        services.AddScoped<WelcomeWalletProvisioningService>();
        services.AddScoped<IWelcomeWalletProvisioner, InMemoryWelcomeWalletProvisionerAdapter>();
        services.AddScoped<WalletQueryService>();
        services.AddScoped<TableEscrowService>();
    }
}
