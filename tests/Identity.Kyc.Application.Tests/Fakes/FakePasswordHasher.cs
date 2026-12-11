namespace Identity.Kyc.Application.Tests;

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public int HashCallCount { get; private set; }

    public int VerifyCallCount { get; private set; }

    public string HashPassword(string plainTextPassword)
    {
        HashCallCount++;
        return "hashed:" + plainTextPassword;
    }

    public bool VerifyPassword(string plainTextPassword, string passwordHash)
    {
        VerifyCallCount++;
        return string.Equals(passwordHash, "hashed:" + plainTextPassword, StringComparison.Ordinal);
    }
}
