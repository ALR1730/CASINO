using Identity.Kyc.Domain;

namespace Identity.Kyc.Application.Tests;

internal sealed class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly Dictionary<string, RefreshToken> _byHash = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<RefreshToken> Tokens => _byHash.Values;

    public List<Guid> UpdatedTokenIds { get; } = [];

    public List<Guid> RevokeFamilyCalls { get; } = [];

    public void Seed(RefreshToken refreshToken) => _byHash[refreshToken.TokenHash] = refreshToken;

    public Task<RefreshToken?> FindByHashAsync(string tokenSha256Hex, CancellationToken cancellationToken = default)
    {
        _byHash.TryGetValue(tokenSha256Hex.Trim(), out RefreshToken? refreshToken);
        return Task.FromResult(refreshToken);
    }

    public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        _byHash[refreshToken.TokenHash] = refreshToken;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        _byHash[refreshToken.TokenHash] = refreshToken;
        UpdatedTokenIds.Add(refreshToken.Id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RefreshToken>> ListByFamilyIdAsync(Guid tokenFamilyId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<RefreshToken> family = _byHash.Values
            .Where(token => token.TokenFamilyId == tokenFamilyId)
            .ToList();
        return Task.FromResult(family);
    }

    public Task RevokeFamilyAsync(Guid tokenFamilyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        RevokeFamilyCalls.Add(tokenFamilyId);
        return Task.CompletedTask;
    }
}
