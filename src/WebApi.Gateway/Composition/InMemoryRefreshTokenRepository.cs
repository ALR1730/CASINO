using Identity.Kyc.Application;
using Identity.Kyc.Domain;

namespace WebApi.Gateway.Composition;

internal sealed class InMemoryRefreshTokenRepository : IRefreshTokenRepository
{
    private static readonly string SentinelRevokedHash = new('0', RefreshToken.Sha256HexLength);
    private readonly object _gate = new();
    private readonly Dictionary<string, RefreshToken> _byHash = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, RefreshToken> _byId = new();

    public Task<RefreshToken?> FindByHashAsync(string tokenSha256Hex, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _byHash.TryGetValue(tokenSha256Hex.Trim(), out RefreshToken? token);
            return Task.FromResult(token);
        }
    }

    public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _byHash[refreshToken.TokenHash] = refreshToken;
            _byId[refreshToken.Id] = refreshToken;
        }

        InMemoryIdentityUnitOfWork.RegisterRollback(() =>
        {
            lock (_gate)
            {
                _byHash.Remove(refreshToken.TokenHash);
                _byId.Remove(refreshToken.Id);
            }
        });

        return Task.CompletedTask;
    }

    public Task UpdateAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _byHash[refreshToken.TokenHash] = refreshToken;
            _byId[refreshToken.Id] = refreshToken;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RefreshToken>> ListByFamilyIdAsync(Guid tokenFamilyId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IReadOnlyList<RefreshToken> family = _byId.Values
                .Where(token => token.TokenFamilyId == tokenFamilyId)
                .ToList();
            return Task.FromResult(family);
        }
    }

    public Task RevokeFamilyAsync(Guid tokenFamilyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            foreach (RefreshToken token in _byId.Values.Where(item => item.TokenFamilyId == tokenFamilyId && item.RevokedAtUtc is null))
            {
                _ = token.Rotate(SentinelRevokedHash, revokedAtUtc, revokedAtUtc.AddSeconds(1), "family-revoked");
            }
        }

        return Task.CompletedTask;
    }
}
