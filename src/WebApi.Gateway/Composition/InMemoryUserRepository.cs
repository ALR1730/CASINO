using Identity.Kyc.Application;
using Identity.Kyc.Domain;

namespace WebApi.Gateway.Composition;

internal sealed class InMemoryUserRepository : IUserRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<string, User> _byEmail = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, User> _byId = new();

    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _byEmail.TryGetValue(normalizedEmail.Trim(), out User? user);
            return Task.FromResult(user);
        }
    }

    public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _byId.TryGetValue(userId, out User? user);
            return Task.FromResult(user);
        }
    }

    public Task AddAsync(User user, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _byEmail[user.Email] = user;
            _byId[user.Id] = user;
        }

        InMemoryIdentityUnitOfWork.RegisterRollback(() =>
        {
            lock (_gate)
            {
                _byEmail.Remove(user.Email);
                _byId.Remove(user.Id);
            }
        });

        return Task.CompletedTask;
    }
}
