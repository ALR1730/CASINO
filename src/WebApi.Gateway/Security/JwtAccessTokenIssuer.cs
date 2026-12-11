using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Core.Contracts.V1;
using Identity.Kyc.Application;
using Identity.Kyc.Domain;
using Microsoft.IdentityModel.Tokens;

namespace WebApi.Gateway.Security;

internal sealed class JwtAccessTokenIssuer : IAccessTokenIssuer
{
    private const int MinimumSigningKeyLength = 32;
    private readonly byte[] _signingKeyBytes;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly TimeProvider _timeProvider;

    public JwtAccessTokenIssuer(IConfiguration configuration, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        string? key = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < MinimumSigningKeyLength)
        {
            throw new InvalidOperationException(
                $"Jwt:SigningKey no está configurada o es demasiado corta (mínimo {MinimumSigningKeyLength} caracteres).");
        }

        _signingKeyBytes = Encoding.UTF8.GetBytes(key);
        _issuer = configuration["Jwt:Issuer"] ?? "alr-poker-platform";
        _audience = configuration["Jwt:Audience"] ?? "alr-poker-platform-clients";
    }

    public AccessTokenIssueResult Issue(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        DateTimeOffset expiresAtUtc = nowUtc.AddMinutes(ContractConstants.AccessTokenLifetimeMinutes);
        string tokenId = Guid.CreateVersion7().ToString("N");

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, tokenId),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("display_name", user.DisplayName),
            new Claim("country_code", user.CountryCode),
            new Claim("kyc_status", user.KycState.ToString())
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(_signingKeyBytes),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: nowUtc.UtcDateTime,
            expires: expiresAtUtc.UtcDateTime,
            signingCredentials: credentials);

        string accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        return new AccessTokenIssueResult(accessToken, expiresAtUtc, tokenId);
    }
}
