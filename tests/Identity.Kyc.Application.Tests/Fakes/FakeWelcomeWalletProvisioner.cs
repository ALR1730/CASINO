using Core.Domain;

namespace Identity.Kyc.Application.Tests;

internal sealed record WalletProvisionerCall(Guid UserId, string IdempotencyKey);

internal sealed class FakeWelcomeWalletProvisioner : IWelcomeWalletProvisioner
{
    private Result _nextResult = Result.Success();

    public List<WalletProvisionerCall> Calls { get; } = [];

    public void FailNext(string errorCode, string errorMessage) =>
        _nextResult = Result.Failure(new DomainError(errorCode, errorMessage));

    public Task<Result> ProvisionAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        Calls.Add(new WalletProvisionerCall(userId, idempotencyKey));
        return Task.FromResult(_nextResult);
    }
}
