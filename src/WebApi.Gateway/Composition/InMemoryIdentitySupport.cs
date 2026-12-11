using Core.Domain;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;

namespace WebApi.Gateway.Composition;

internal sealed class InMemoryCountryFeatureFlagRepository : ICountryFeatureFlagRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<string, CountryFeatureFlags> _flags = new(StringComparer.OrdinalIgnoreCase);

    public void Seed(CountryFeatureFlags flags)
    {
        lock (_gate)
        {
            _flags[flags.CountryCode] = flags;
        }
    }

    public Task<CountryFeatureFlags?> FindByCountryCodeAsync(string countryCode, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _flags.TryGetValue(countryCode.Trim(), out CountryFeatureFlags? flags);
            return Task.FromResult(flags);
        }
    }
}

internal sealed class InMemoryWelcomeWalletProvisioner : IWelcomeWalletProvisioner
{
    public Task<Result> ProvisionAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success());
}

internal sealed class InMemoryIdentityUnitOfWork : IIdentityUnitOfWork
{
    private static readonly AsyncLocal<Stack<Action>?> ActiveRollbacks = new();

    public static void RegisterRollback(Action undoAction) => ActiveRollbacks.Value?.Push(undoAction);

    public Task<IIdentityTransaction> BeginAsync(CancellationToken cancellationToken = default)
    {
        var rollbacks = new Stack<Action>();
        ActiveRollbacks.Value = rollbacks;
        return Task.FromResult<IIdentityTransaction>(new InMemoryTransaction(rollbacks));
    }

    private sealed class InMemoryTransaction(Stack<Action> rollbacks) : IIdentityTransaction
    {
        private bool _completed;

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            _completed = true;
            rollbacks.Clear();
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            _completed = true;
            while (rollbacks.Count > 0)
            {
                rollbacks.Pop().Invoke();
            }

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            if (!_completed)
            {
                while (rollbacks.Count > 0)
                {
                    rollbacks.Pop().Invoke();
                }
            }

            ActiveRollbacks.Value = null;
            return ValueTask.CompletedTask;
        }
    }
}
