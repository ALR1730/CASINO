using System.Security.Cryptography;
using System.Text;
using Identity.Kyc.Application;
using Konscious.Security.Cryptography;

namespace WebApi.Gateway.Security;

internal sealed class Argon2PasswordHasher : IPasswordHasher
{
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;

    public string HashPassword(string plainTextPassword)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plainTextPassword);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var parameters = new Argon2Parameters(
            Argon2Parameters.DefaultMemorySizeKb,
            Argon2Parameters.DefaultIterations,
            Argon2Parameters.DefaultParallelism);
        byte[] hash = ComputeHash(plainTextPassword, salt, parameters, HashSizeBytes);

        return string.Join(
            '$',
            "argon2id",
            $"m={parameters.MemorySizeKb},t={parameters.Iterations},p={parameters.Parallelism}",
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    public bool VerifyPassword(string plainTextPassword, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(plainTextPassword) || string.IsNullOrWhiteSpace(passwordHash))
        {
            return false;
        }

        string[] parts = passwordHash.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4 || !string.Equals(parts[0], "argon2id", StringComparison.Ordinal))
        {
            return false;
        }

        if (!Argon2Parameters.TryParse(parts[1], out Argon2Parameters parameters))
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expectedHash = Convert.FromBase64String(parts[3]);
            byte[] actualHash = ComputeHash(plainTextPassword, salt, parameters, expectedHash.Length);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] ComputeHash(string password, byte[] salt, Argon2Parameters parameters, int hashLength)
    {
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            DegreeOfParallelism = parameters.Parallelism,
            Iterations = parameters.Iterations,
            MemorySize = parameters.MemorySizeKb
        };

        return argon2.GetBytes(hashLength);
    }
}
