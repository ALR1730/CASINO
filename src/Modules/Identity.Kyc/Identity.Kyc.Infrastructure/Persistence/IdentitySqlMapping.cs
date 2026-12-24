using Identity.Kyc.Domain;

namespace Identity.Kyc.Infrastructure.Persistence;

internal static class IdentitySqlMapping
{
    public static string ToDb(KycStatus status) => status switch
    {
        KycStatus.NotStarted => "NOT_STARTED",
        KycStatus.Pending => "PENDING",
        KycStatus.Verified => "VERIFIED",
        KycStatus.Rejected => "REJECTED",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Estado KYC no soportado.")
    };

    public static KycStatus ParseKycStatus(string value) => value switch
    {
        "NOT_STARTED" => KycStatus.NotStarted,
        "PENDING" => KycStatus.Pending,
        "VERIFIED" => KycStatus.Verified,
        "REJECTED" => KycStatus.Rejected,
        _ => throw new FormatException($"Estado KYC desconocido en base de datos: '{value}'.")
    };
}
