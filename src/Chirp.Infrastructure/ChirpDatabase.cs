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
    ///
    /// The value is normalised before parsing because it is usually
    /// pasted by hand into a dashboard: surrounding quotes, a leading
    /// "DATABASE_URL=" or "psql " prefix, and line-wrap newlines are
    /// stripped. A quoted URI otherwise falls through to Npgsql as a
    /// keyword connection string and only fails when the store first
    /// connects, with an opaque host-parsing error.
    /// </summary>
    public static string? ResolveConnectionString(
        string? databaseUrl, string? configuredConnectionString)
    {
        var raw = !string.IsNullOrWhiteSpace(databaseUrl)
            ? databaseUrl
            : configuredConnectionString;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = NormalizeRawValue(raw);
        return IsPostgresUri(value)
            ? ConvertUriToConnectionString(value)
            : NormalizeKeywordConnectionString(value);
    }

    /// <summary>
    /// One-line, secret-free description of the database configuration
    /// for startup logs: source, scheme, host, port, database,
    /// username, password length and which special-character classes
    /// the password contains, the resolved connection-string keys, and
    /// shape flags of the raw value (quoted, prefixed, wrapped, ...).
    /// The password itself is never included. When the live login
    /// fails with a host-parsing error this line shows exactly what
    /// shape of value the app received, which is otherwise invisible.
    /// </summary>
    public static string SafeDiagnostic(
        string? databaseUrl, string? configuredConnectionString, string? resolved)
    {
        var source = !string.IsNullOrWhiteSpace(databaseUrl)
            ? "DATABASE_URL"
            : !string.IsNullOrWhiteSpace(configuredConnectionString)
                ? "ConnectionStrings__ChirpDb"
                : "none";
        var raw = source == "DATABASE_URL" ? databaseUrl
            : source == "ConnectionStrings__ChirpDb" ? configuredConnectionString
            : null;

        var parts = new List<string> { $"source={source}" };
        if (raw is not null)
        {
            var trimmed = raw.Trim();
            parts.Add($"rawLength={raw.Length}");
            parts.Add($"scheme={SchemeOf(trimmed)}");
            var flags = RawShapeFlags(raw, trimmed);
            parts.Add($"rawFlags=[{string.Join(",", flags)}]");
        }

        if (resolved is null)
        {
            parts.Add(source == "none" ? "resolved=none" : "resolved=FAILED");
            return "Chirp DB diagnostic: " + string.Join(" ", parts);
        }

        try
        {
            var builder = new NpgsqlConnectionStringBuilder(resolved);
            parts.Add($"host={builder.Host}");
            parts.Add($"port={builder.Port}");
            parts.Add($"database={builder.Database}");
            parts.Add($"username={builder.Username}");
            var password = builder.Password ?? string.Empty;
            parts.Add($"passwordLength={password.Length}");
            parts.Add(
                $"passwordSpecial=[{string.Join(",", SpecialCharClasses(password))}]");
            parts.Add($"sslMode={builder.SslMode}");
            parts.Add(
                $"keys=[{string.Join(",", builder.Keys.Cast<string>())}]");
        }
        catch (Exception ex)
        {
            // Shape only, never the value: it contains the password.
            parts.Add($"resolvedParseError={ex.GetType().Name}");
            parts.Add($"resolvedLength={resolved.Length}");
            parts.Add($"resolvedContainsScheme={ContainsScheme(resolved)}");
        }

        return "Chirp DB diagnostic: " + string.Join(" ", parts);
    }

    // ------------------------------------------------------------ raw value

    private static bool IsPostgresUri(string value) =>
        value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsScheme(string value) =>
        value.Contains("postgres://", StringComparison.OrdinalIgnoreCase)
        || value.Contains("postgresql://", StringComparison.OrdinalIgnoreCase);

    private static string SchemeOf(string trimmed)
    {
        var normalized = NormalizeRawValue(trimmed);
        if (normalized.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return "postgresql";
        }

        if (normalized.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase))
        {
            return "postgres";
        }

        return ContainsScheme(trimmed) ? "postgres-embedded" : "npgsql-keywords";
    }

    private static List<string> RawShapeFlags(string raw, string trimmed)
    {
        var flags = new List<string>();
        if (raw.Length != trimmed.Length) flags.Add("outer-whitespace");
        if (trimmed.StartsWith('"') || trimmed.StartsWith('\'')) flags.Add("quoted");
        if (trimmed.StartsWith("DATABASE_URL=", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith(
                "ConnectionStrings__ChirpDb=", StringComparison.OrdinalIgnoreCase))
        {
            flags.Add("name-prefix");
        }

        if (trimmed.StartsWith("psql ", StringComparison.OrdinalIgnoreCase))
        {
            flags.Add("psql-prefix");
        }

        if (!IsPostgresUri(trimmed) && ContainsScheme(trimmed))
        {
            flags.Add("embedded-scheme");
        }

        if (trimmed.Any(char.IsWhiteSpace)) flags.Add("inner-whitespace");
        if (trimmed.Contains('\n') || trimmed.Contains('\r')) flags.Add("newline");
        if (trimmed.StartsWith('\uFEFF')) flags.Add("bom");
        return flags;
    }

    /// <summary>
    /// Strips the artefacts of hand-pasting a connection string into a
    /// hosting dashboard: BOM, surrounding quotes (possibly nested),
    /// a leading "DATABASE_URL=" / "psql " prefix, angle brackets, and
    /// line-wrap newlines inside a URI.
    /// </summary>
    private static string NormalizeRawValue(string raw)
    {
        var value = raw.Trim().TrimStart('\uFEFF').Trim();

        foreach (var prefix in new[] { "DATABASE_URL=", "ConnectionStrings__ChirpDb=" })
        {
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                value = value[prefix.Length..].Trim();
                break;
            }
        }

        // A URI embedded in something else (e.g. the whole
        // `psql "postgresql://..."` command Render shows) — take the
        // URI itself. A keyword string whose Host value is a URI
        // ("Host=postgres://...;Database=...") is left alone here;
        // NormalizeKeywordConnectionString converts that host.
        if (!IsPostgresUri(value) && ContainsScheme(value))
        {
            var start = value.IndexOf("postgres", StringComparison.OrdinalIgnoreCase);
            if (!value[..start].Contains('='))
            {
                value = value[start..].Trim();
            }
        }

        for (var i = 0; i < 3; i++)
        {
            var unquoted = StripSurroundingQuotes(value);
            if (unquoted == value)
            {
                break;
            }

            value = unquoted.Trim();
        }

        if (value.EndsWith('>') && ContainsScheme(value))
        {
            value = value[..^1].Trim();
        }

        if (IsPostgresUri(value))
        {
            // Line-wrapped paste. A real space in an unescaped password
            // is kept; CR/LF/TAB never belong in the value.
            value = value.Replace("\r", string.Empty)
                .Replace("\n", string.Empty)
                .Replace("\t", string.Empty)
                .Trim();
            value = StripSurroundingQuotes(value).Trim();
        }

        return value;
    }

    private static string StripSurroundingQuotes(string value)
    {
        if (value.Length >= 2
            && ((value[0] == '"' && value[^1] == '"')
                || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        // Trailing quote left over from an embedded URI extraction.
        if (value.Length >= 2 && IsPostgresUri(value)
            && (value[^1] == '"' || value[^1] == '\''))
        {
            return value[..^1];
        }

        return value;
    }

    // ------------------------------------------------------------ URI form

    private static string ConvertUriToConnectionString(string value)
    {
        // Parse manually instead of System.Uri: Render internal URLs
        // (postgres://user:pass@dpg-xxxx-a/dbname) have no explicit port
        // and a bare hostname, which Uri rejects with
        // UriFormatException "Invalid port specified".
        //
        // Split at the LAST '@' first: an unescaped password may itself
        // contain '@', '/', '?' and '#', so the path/query/fragment
        // separators are only meaningful after the host separator.
        var rest = value[(value.IndexOf("://", StringComparison.Ordinal) + 3)..];

        var userInfo = string.Empty;
        var hostPathQuery = rest;
        var atIndex = rest.LastIndexOf('@');
        if (atIndex >= 0)
        {
            userInfo = rest[..atIndex];
            hostPathQuery = rest[(atIndex + 1)..];
        }

        var query = string.Empty;
        var queryIndex = hostPathQuery.IndexOf('?');
        if (queryIndex >= 0)
        {
            query = hostPathQuery[(queryIndex + 1)..];
            hostPathQuery = hostPathQuery[..queryIndex];
        }

        var fragmentIndex = hostPathQuery.IndexOf('#');
        if (fragmentIndex >= 0)
        {
            hostPathQuery = hostPathQuery[..fragmentIndex];
        }

        var database = string.Empty;
        var hostPort = hostPathQuery;
        var pathIndex = hostPathQuery.IndexOf('/');
        if (pathIndex >= 0)
        {
            // First path segment is the database; ignore a trailing
            // slash or extra segments from a sloppy paste.
            database = Uri.UnescapeDataString(
                hostPathQuery[(pathIndex + 1)..].Split('/')[0]);
            hostPort = hostPathQuery[..pathIndex];
        }

        var (host, port) = ParseHostPort(hostPort);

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

        ApplyQueryParameters(builder, query);
        return builder.ConnectionString;
    }

    /// <summary>
    /// Parses "host", "host:port", "[ipv6]", "[ipv6]:port" and the
    /// comma-separated multi-host form. Returns the Host value for
    /// Npgsql (bare host, bracketed IPv6, or "h1:p1,h2:p2" list) and
    /// the default port. Throws a clear error — without echoing the
    /// value, which could contain password fragments if the URL was
    /// malformed — instead of letting Npgsql fail later inside the
    /// store constructor with "Couldn't parse host part".
    /// </summary>
    private static (string Host, int Port) ParseHostPort(string hostPort)
    {
        var entries = hostPort.Split(
            ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (entries.Length == 0)
        {
            throw new ArgumentException(
                "DATABASE_URL has no host. Expected " +
                "postgres://user:password@host[:port]/database.");
        }

        var hosts = new List<string>();
        var defaultPort = 5432;
        var first = true;
        foreach (var entry in entries)
        {
            var (host, port) = ParseSingleHostPort(entry);
            if (first && port is not null)
            {
                defaultPort = port.Value;
            }

            first = false;
            hosts.Add(entries.Length == 1 || port is null
                ? host
                : $"{host}:{port.Value}");
        }

        return (string.Join(",", hosts), defaultPort);
    }

    private static (string Host, int? Port) ParseSingleHostPort(string entry)
    {
        var value = Uri.UnescapeDataString(entry.Trim());
        string host;
        int? port = null;

        if (value.StartsWith('['))
        {
            var close = value.IndexOf(']');
            if (close < 0)
            {
                throw new ArgumentException(
                    "DATABASE_URL host has an unterminated '[' IPv6 bracket.");
            }

            host = value[..(close + 1)];
            var tail = value[(close + 1)..];
            if (tail.Length > 0)
            {
                if (!tail.StartsWith(':') || !int.TryParse(tail[1..], out var parsed))
                {
                    throw new ArgumentException(
                        "DATABASE_URL host has an invalid port after the IPv6 address.");
                }

                port = parsed;
            }
        }
        else
        {
            var colonIndex = value.LastIndexOf(':');
            if (colonIndex >= 0)
            {
                // A bare IPv6 address has several colons and no port;
                // host:port has exactly one. Anything else with a
                // non-numeric tail is a malformed port.
                if (value.IndexOf(':') == colonIndex)
                {
                    if (!int.TryParse(value[(colonIndex + 1)..], out var parsed))
                    {
                        throw new ArgumentException(
                            "DATABASE_URL host has a non-numeric port.");
                    }

                    host = value[..colonIndex];
                    port = parsed;
                }
                else
                {
                    host = $"[{value}]";
                }
            }
            else
            {
                host = value;
            }
        }

        host = host.Trim();
        if (!host.StartsWith('['))
        {
            host = host.TrimEnd('.');
        }

        if (host.Length == 0
            || host.Any(c => char.IsWhiteSpace(c) || c is '/' or '?' or '#' or ';' or '='))
        {
            throw new ArgumentException(
                "DATABASE_URL host is empty or contains characters that " +
                "cannot be in a hostname. Check the value copied into " +
                "the DATABASE_URL environment variable.");
        }

        if (port is <= 0 or > 65535)
        {
            throw new ArgumentException("DATABASE_URL port is out of range.");
        }

        return (host, port);
    }

    /// <summary>
    /// Applies URI query parameters. Known libpq-style names are mapped
    /// to their Npgsql equivalents; anything else is tried against the
    /// builder and ignored if Npgsql does not recognise it — an
    /// unknown key must not take the whole app down (the builder
    /// indexer throws ArgumentException for e.g. "channel_binding"
    /// and any invented key).
    /// </summary>
    private static void ApplyQueryParameters(
        NpgsqlConnectionStringBuilder builder, string query)
    {
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            var key = Uri.UnescapeDataString(parts[0]).Trim().ToLowerInvariant();
            var val = Uri.UnescapeDataString(parts[1]);
            try
            {
                switch (key)
                {
                    case "sslmode":
                        builder.SslMode = ParseSslMode(val) ?? builder.SslMode;
                        break;
                    case "channel_binding":
                        if (Enum.TryParse<ChannelBinding>(
                                val.Replace("_", string.Empty), ignoreCase: true,
                                out var binding))
                        {
                            builder.ChannelBinding = binding;
                        }

                        break;
                    case "connect_timeout":
                        if (int.TryParse(val, out var timeout))
                        {
                            builder.Timeout = timeout;
                        }

                        break;
                    case "application_name":
                        builder.ApplicationName = val;
                        break;
                    case "options":
                        builder.Options = val;
                        break;
                    // Host/credentials in the query would silently
                    // override the authority part; never honour them.
                    case "host":
                    case "port":
                    case "dbname":
                    case "database":
                    case "user":
                    case "username":
                    case "password":
                        break;
                    default:
                        builder[key] = val;
                        break;
                }
            }
            catch (ArgumentException)
            {
                // Unrecognised key or value: ignore it rather than
                // failing startup. SafeDiagnostic lists the keys that
                // did make it into the resolved string.
            }
        }
    }

    // ------------------------------------------------------- keyword form

    private static string NormalizeKeywordConnectionString(string value)
    {
        // Parse and re-emit so quoting/escaping is canonical. A URI
        // pasted as the Host value (or as the whole configured string,
        // handled earlier) is converted instead of being handed to
        // Npgsql as a hostname, which fails host parsing on connect.
        var builder = new NpgsqlConnectionStringBuilder(value);
        if (builder.Host is not null && ContainsScheme(builder.Host))
        {
            return ConvertUriToConnectionString(
                NormalizeRawValue(builder.Host.Split(';')[0]));
        }

        if (builder.Host is not null && !builder.Host.StartsWith('['))
        {
            builder.Host = builder.Host.Trim().TrimEnd('.');
        }

        return builder.ConnectionString;
    }

    // ------------------------------------------------------------ helpers

    /// <summary>
    /// TLS default when the URL carries no sslmode. Public hosts (Neon,
    /// Render external URLs) require TLS. A bare hostname with no dot
    /// is a private-network address — Render internal database URLs
    /// look like postgres://user:pass@dpg-xxxx-a/dbname and their
    /// server does not offer SSL at all, so SslMode.Require there
    /// fails every connection. That failure happens lazily on the
    /// first request that builds the store (login), while /health
    /// stays ok.
    /// </summary>
    private static SslMode DefaultSslMode(string host)
    {
        var first = host.Split(',')[0].Trim().Trim('[', ']');
        // Multi-host entries carry their own port ("h1:5432,h2:5433").
        var portColon = first.LastIndexOf(':');
        if (portColon > 0 && first.IndexOf(':') == portColon
            && int.TryParse(first[(portColon + 1)..], out _))
        {
            first = first[..portColon];
        }
        var isPrivate =
            !first.Contains('.')
            || first.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || first.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
            || first == "::1"
            || (first.Contains(':')
                && (first.StartsWith("fe80:", StringComparison.OrdinalIgnoreCase)
                    || first.StartsWith("fc", StringComparison.OrdinalIgnoreCase)
                    || first.StartsWith("fd", StringComparison.OrdinalIgnoreCase)))
            || first.StartsWith("10.", StringComparison.Ordinal)
            || first.StartsWith("192.168.", StringComparison.Ordinal)
            || Is172Private(first);
        return isPrivate ? SslMode.Disable : SslMode.Require;
    }

    private static bool Is172Private(string host)
    {
        var octets = host.Split('.');
        return octets.Length == 4
            && octets[0] == "172"
            && int.TryParse(octets[1], out var second)
            && second is >= 16 and <= 31;
    }

    private static SslMode? ParseSslMode(string value) =>
        value.Trim().ToLowerInvariant().Replace('_', '-') switch
        {
            "disable" => SslMode.Disable,
            "prefer" => SslMode.Prefer,
            "require" or "required" => SslMode.Require,
            "verify-ca" => SslMode.VerifyCA,
            "verify-full" => SslMode.VerifyFull,
            _ => null,
        };

    private static IEnumerable<string> SpecialCharClasses(string password)
    {
        (char Char, string Name)[] classes =
        {
            (';', "semicolon"), ('\'', "single-quote"), ('"', "double-quote"),
            ('=', "equals"), ('@', "at"), (':', "colon"), ('/', "slash"),
            ('?', "question"), ('#', "hash"), ('[', "open-bracket"),
            (']', "close-bracket"), (' ', "space"), ('%', "percent"),
            ('+', "plus"), ('&', "ampersand"), ('\\', "backslash"),
        };
        foreach (var (c, name) in classes)
        {
            if (password.Contains(c))
            {
                yield return name;
            }
        }

        if (password.Any(char.IsWhiteSpace) && !password.Contains(' '))
        {
            yield return "whitespace";
        }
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
