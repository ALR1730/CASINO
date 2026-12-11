using Identity.Kyc.Domain;

namespace Identity.Kyc.Application.Tests;

internal sealed class FakeCountryFeatureFlagRepository : ICountryFeatureFlagRepository
{
    private readonly Dictionary<string, CountryFeatureFlags> _byCountryCode = new(StringComparer.OrdinalIgnoreCase);

    public void Seed(CountryFeatureFlags flags) => _byCountryCode[flags.CountryCode] = flags;

    public Task<CountryFeatureFlags?> FindByCountryCodeAsync(string countryCode, CancellationToken cancellationToken = default)
    {
        _byCountryCode.TryGetValue(countryCode.Trim(), out CountryFeatureFlags? flags);
        return Task.FromResult(flags);
    }
}
