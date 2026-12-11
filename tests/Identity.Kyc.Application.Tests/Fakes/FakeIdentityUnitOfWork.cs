namespace Identity.Kyc.Application.Tests;

internal sealed class FakeIdentityUnitOfWork : IIdentityUnitOfWork
{
    public List<FakeIdentityTransaction> Transactions { get; } = [];

    public Task<IIdentityTransaction> BeginAsync(CancellationToken cancellationToken = default)
    {
        var transaction = new FakeIdentityTransaction();
        Transactions.Add(transaction);
        return Task.FromResult<IIdentityTransaction>(transaction);
    }
}

internal sealed class FakeIdentityTransaction : IIdentityTransaction
{
    public int CommitCount { get; private set; }

    public int RollbackCount { get; private set; }

    public bool IsDisposed { get; private set; }

    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        CommitCount++;
        return Task.CompletedTask;
    }

    public Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        RollbackCount++;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}
