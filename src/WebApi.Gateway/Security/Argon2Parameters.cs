namespace WebApi.Gateway.Security;

internal readonly record struct Argon2Parameters(int MemorySizeKb, int Iterations, int Parallelism)
{
    public const int DefaultParallelism = 2;
    public const int DefaultIterations = 3;
    public const int DefaultMemorySizeKb = 65_536;

    public static bool TryParse(string encoded, out Argon2Parameters parameters)
    {
        parameters = default;
        int memorySizeKb = 0;
        int iterations = 0;
        int parallelism = 0;

        string[] segments = encoded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length != 3)
        {
            return false;
        }

        foreach (string segment in segments)
        {
            string[] pair = segment.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !int.TryParse(pair[1], out int value) || value <= 0)
            {
                return false;
            }

            switch (pair[0])
            {
                case "m":
                    memorySizeKb = value;
                    break;
                case "t":
                    iterations = value;
                    break;
                case "p":
                    parallelism = value;
                    break;
                default:
                    return false;
            }
        }

        if (memorySizeKb <= 0 || iterations <= 0 || parallelism <= 0)
        {
            return false;
        }

        parameters = new Argon2Parameters(memorySizeKb, iterations, parallelism);
        return true;
    }
}
