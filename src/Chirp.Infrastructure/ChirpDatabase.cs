using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace Chirp.Infrastructure;

/// <summary>
/// Resolves the PostgreSQL connection string from the environment.
/// The connection string is a secret: it is only ever read from
/// DATABASE_URL or ConnectionStrings__ChirpDb, never committed.
/// </summary>
public static class ChirpDatabase
{
    /// <summary>
    /// Returns an Npgsql connection string, or null when no database is
    /// configured (the app then runs on the in-memory demo store).
    /// Accepts both a full Npgsql connection string and the
    /// postgres://user:password@host:port/database URI form that Neon
    /// and Render hand out as DATABASE_URL.
    /// </summary>
    public static string? ResolveConnectionString(
        string? databaseUrl, string? configuredConnectionString)
    {
        if (!string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return configuredConnectionString.Trim();
        }

        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            return null;
        }

        var value = databaseUrl.Trim();
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            // Already an Npgsql-style connection string.
            return value;
        }

        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1
                ? Uri.UnescapeDataString(userInfo[1])
                : string.Empty,
            // Neon and Render Postgres require TLS.
            SslMode = SslMode.Require,
        };

        // Preserve query parameters such as ?sslmode=require&channel_binding=require.
        foreach (var pair in uri.Query.TrimStart('?')
                     .Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2
                && !parts[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
            {
                builder[parts[0]] = Uri.UnescapeDataString(parts[1]);
            }
        }

        return builder.ConnectionString;
    }

    public static DbContextOptions<ChirpDbContext> NpgsqlOptions(string connectionString) =>
        new DbContextOptionsBuilder<ChirpDbContext>()
            .UseNpgsql(connectionString)
            .Options;
}

/// <summary>
/// Lets `dotnet ef migrations` build the context without running the API.
/// Uses DATABASE_URL when present, otherwise a placeholder local string;
/// generating a migration never opens a connection.
/// </summary>
public sealed class ChirpDbContextFactory : IDesignTimeDbContextFactory<ChirpDbContext>
{
    public ChirpDbContext CreateDbContext(string[] args)
    {
        var connectionString = ChirpDatabase.ResolveConnectionString(
            Environment.GetEnvironmentVariable("DATABASE_URL"),
            Environment.GetEnvironmentVariable("ConnectionStrings__ChirpDb"))
            ?? "Host=localhost;Port=5432;Database=chirp;Username=chirp;Password=chirp";
        return new ChirpDbContext(ChirpDatabase.NpgsqlOptions(connectionString));
    }
}
