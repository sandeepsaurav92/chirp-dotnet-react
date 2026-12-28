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
    ///
    /// DATABASE_URL wins when both are set: it is the value the hosting
    /// platform itself provides, so it is always the canonical one. A
    /// hand-written ConnectionStrings__ChirpDb workaround (added while
    /// DATABASE_URL parsing was broken) must not shadow it — a stale or
    /// malformed workaround string otherwise breaks every request that
    /// touches the store while /health still reports ok.
    /// </summary>
    public static string? ResolveConnectionString(
        string? databaseUrl, string? configuredConnectionString)
    {
        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            return string.IsNullOrWhiteSpace(configuredConnectionString)
                ? null
                : configuredConnectionString.Trim();
        }

        var value = databaseUrl.Trim();
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            // Already an Npgsql-style connection string.
            return value;
        }

        // Parse manually instead of System.Uri: Render internal URLs
        // (postgres://user:pass@dpg-xxxx-a/dbname) have no explicit port
        // and a bare hostname, which Uri rejects with
        // UriFormatException "Invalid port specified".
        var rest = value[(value.IndexOf("://", StringComparison.Ordinal) + 3)..];

        var query = string.Empty;
        var queryIndex = rest.IndexOf('?');
        if (queryIndex >= 0)
        {
            query = rest[(queryIndex + 1)..];
            rest = rest[..queryIndex];
        }

        var database = string.Empty;
        var pathIndex = rest.IndexOf('/');
        if (pathIndex >= 0)
        {
            database = Uri.UnescapeDataString(rest[(pathIndex + 1)..]);
            rest = rest[..pathIndex];
        }

        // Userinfo may itself contain '@' in an unescaped password, so
        // split at the last '@'.
        var userInfo = string.Empty;
        var atIndex = rest.LastIndexOf('@');
        if (atIndex >= 0)
        {
            userInfo = rest[..atIndex];
            rest = rest[(atIndex + 1)..];
        }

        var host = rest;
        var port = 5432;
        var colonIndex = rest.LastIndexOf(':');
        if (colonIndex >= 0 && int.TryParse(rest[(colonIndex + 1)..], out var parsedPort))
        {
            host = rest[..colonIndex];
            port = parsedPort;
        }

        var credentials = userInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = port,
            Database = database,
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length > 1
                ? Uri.UnescapeDataString(credentials[1])
                : string.Empty,
            SslMode = DefaultSslMode(host),
        };

        // Preserve query parameters such as ?sslmode=require&channel_binding=require.
        // An explicit sslmode in the URL always wins over the default.
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            if (parts[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
            {
                builder.SslMode = ParseSslMode(Uri.UnescapeDataString(parts[1]))
                    ?? builder.SslMode;
            }
            else
            {
                builder[parts[0]] = Uri.UnescapeDataString(parts[1]);
            }
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// TLS default when the URL carries no sslmode. Public hosts (Neon,
    /// Render external URLs) require TLS. A bare hostname with no dot is
    /// a private-network address — Render internal database URLs look
    /// like postgres://user:pass@dpg-xxxx-a/dbname and their server does
    /// not offer SSL at all, so SslMode.Require there fails every
    /// connection with "SSL connection requested. No SSL enabled
    /// connection from this host is configured." That failure happens
    /// lazily on the first request that builds the store (login), while
    /// /health stays ok — exactly the live bug this guards against.
    /// </summary>
    private static SslMode DefaultSslMode(string host) =>
        host.Contains('.') ? SslMode.Require : SslMode.Disable;

    private static SslMode? ParseSslMode(string value) =>
        value.Trim().ToLowerInvariant() switch
        {
            "disable" => SslMode.Disable,
            "prefer" => SslMode.Prefer,
            "require" => SslMode.Require,
            "verify-ca" => SslMode.VerifyCA,
            "verify-full" => SslMode.VerifyFull,
            _ => null,
        };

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
