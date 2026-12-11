using Identity.Kyc.Domain;

namespace Identity.Kyc.Application.Tests;

internal sealed class FakeAccessTokenIssuer : IAccessTokenIssuer
{
    private readonly DateTimeOffset _expiresAtUtc;

    public FakeAccessTokenIssuer(DateTimeOffset expiresAtUtc)
    {
        _expiresAtUtc = expiresAtUtc;
    }

    public List<User> IssuedUsers { get; } = [];

    public List<AccessTokenIssueResult> IssuedTokens { get; } = [];

    public AccessTokenIssueResult LastIssued => IssuedTokens[^1];

    public AccessTokenIssueResult Issue(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        IssuedUsers.Add(user);
        var result = new AccessTokenIssueResult(
            $"access-token-{IssuedTokens.Count + 1}",
            _expiresAtUtc,
            $"jti-{IssuedTokens.Count + 1}");
        IssuedTokens.Add(result);
        return result;
    }
}
