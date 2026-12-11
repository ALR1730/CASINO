using Identity.Kyc.Domain;

namespace Identity.Kyc.Application.Tests;

internal sealed class FakeUserRepository : IUserRepository
{
    private readonly Dictionary<string, User> _byEmail = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<User> Users => _byEmail.Values;

    public void Seed(User user) => _byEmail[user.Email] = user;

    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        _byEmail.TryGetValue(normalizedEmail.Trim(), out User? user);
        return Task.FromResult(user);
    }

    public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        User? user = _byEmail.Values.FirstOrDefault(candidate => candidate.Id == userId);
        return Task.FromResult(user);
    }

    public Task AddAsync(User user, CancellationToken cancellationToken = default)
    {
        _byEmail[user.Email] = user;
        return Task.CompletedTask;
    }
}
