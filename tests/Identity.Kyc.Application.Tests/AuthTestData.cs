namespace Identity.Kyc.Application.Tests;

internal static class AuthTestData
{
    public const string Email = "angel.rosario@alrcompany.do";
    public const string Password = "Sup3r#Secret!";
    public const string DisplayName = "AngelRosario";
    public const string CountryCode = "DO";
    public const string UnsupportedCountryCode = "ZZ";
    public const string ClientIp = "190.166.42.10";
    public const string RotatedClientIp = "190.166.42.11";
    public const string RawRefreshToken = "raw-refresh-token-001";
    public const string RotatedRawRefreshToken = "raw-refresh-token-002";
    public const int AccessTokenTtlMinutes = 14;
}
