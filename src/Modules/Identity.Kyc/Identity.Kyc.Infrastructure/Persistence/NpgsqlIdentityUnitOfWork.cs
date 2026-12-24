using Core.Infrastructure.Persistence;
using Identity.Kyc.Application;

namespace Identity.Kyc.Infrastructure.Persistence;

public sealed class NpgsqlIdentityUnitOfWork(PostgresSession session) : IIdentityUnitOfWork
{
    public async Task<IIdentityTransaction> BeginAsync(CancellationToken cancellationToken = default)
    {
        await session.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        return new NpgsqlIdentityTransaction(session);
    }

    private sealed class NpgsqlIdentityTransaction(PostgresSession session) : IIdentityTransaction
    {
        private bool _completed;

        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await session.CommitAsync(cancellationToken).ConfigureAwait(false);
            _completed = true;
        }

        public async Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            await session.RollbackAsync(cancellationToken).ConfigureAwait(false);
            _completed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_completed)
            {
                await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }
    }
}
