using System.Text;

namespace StockGenie.Api;

public sealed record AppConfig(string DatabaseConnection, string JwtSecret, int Port, string SeedDir)
{
    private const int MinSecretBytes = 32;

    /// <param name="needsSecret">Only serving issues tokens; the other commands run without a secret.</param>
    public static AppConfig FromEnvironment(Func<string, string?> read, bool needsSecret)
    {
        var connection = read("DATABASE_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection))
            throw new ConfigException("DATABASE_CONNECTION is required.");

        var secret = read("JWT_SECRET") ?? "";
        if (needsSecret && Encoding.UTF8.GetByteCount(secret) < MinSecretBytes)
            throw new ConfigException($"JWT_SECRET must be at least {MinSecretBytes} bytes.");

        var port = 8080;
        if (read("PORT") is { Length: > 0 } text && !(int.TryParse(text, out port) && port is > 0 and < 65536))
            throw new ConfigException("PORT must be a port number.");

        var seedDir = read("SEED_DIR") is { Length: > 0 } dir ? dir : Path.Combine(AppContext.BaseDirectory, "seed");
        return new AppConfig(connection, secret, port, seedDir);
    }
}

public sealed class ConfigException(string message) : Exception(message);
