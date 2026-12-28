using Chirp.Infrastructure;
using Npgsql;

namespace Chirp.Tests;

/// <summary>
/// DATABASE_URL parsing. The live deployment 500ed on login with
/// Npgsql "Couldn't parse host part" from the EfChirpStore
/// constructor while the textbook Render internal URL parsed fine
/// locally, so these tests cover every shape a hand-pasted dashboard
/// value can take: surrounding quotes, name/psql prefixes, line-wrap
/// newlines, unescaped special characters in the password, IPv6,
/// trailing-dot hosts, multi-host lists and unknown query keys.
/// Every resolved string must round-trip through
/// NpgsqlConnectionStringBuilder and construct an NpgsqlDataSource
/// (no connection is opened).
/// </summary>
public sealed class ChirpDatabaseTests
{
    private static NpgsqlConnectionStringBuilder ResolveAndRoundTrip(string url)
    {
        var resolved = ChirpDatabase.ResolveConnectionString(url, null);
        Assert.NotNull(resolved);
        var builder = new NpgsqlConnectionStringBuilder(resolved);
        using var dataSource = NpgsqlDataSource.Create(resolved!);
        Assert.NotNull(dataSource);
        return builder;
    }

    [Theory]
    [InlineData("postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb")]
    [InlineData("\"postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb\"")]
    [InlineData("'postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb'")]
    [InlineData("DATABASE_URL=postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb")]
    [InlineData("DATABASE_URL=\"postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb\"")]
    [InlineData("psql \"postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb\"")]
    [InlineData("  postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb  ")]
    [InlineData("postgres://chirp_user:s3cret@dpg-abc123-\na/chirpdb")]
    [InlineData("<postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb>")]
    [InlineData("postgres://chirp_user:s3cret@dpg-abc123-a./chirpdb")]
    [InlineData("postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb/")]
    [InlineData("postgres://chirp_user:s3cret@dpg-abc123-a/chirpdb#fragment")]
    public void RenderInternalUrl_PasteArtefacts_StillResolve(string url)
    {
        var builder = ResolveAndRoundTrip(url);
        Assert.Equal("dpg-abc123-a", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("chirpdb", builder.Database);
        Assert.Equal("chirp_user", builder.Username);
        Assert.Equal("s3cret", builder.Password);
        // Private-network host: no TLS, even with a trailing dot.
        Assert.Equal(SslMode.Disable, builder.SslMode);
    }

    [Theory]
    // URL-encoded password with every special character.
    [InlineData(
        "postgres://u:p%40ss%2Fw%3Frd%23x%3B%27%22%3D%3A%5B%5D%20%25%2B%26@dpg-abc-a/chirpdb",
        "p@ss/w?rd#x;'\"=:[] %+&")]
    // Unescaped password: ';' '\'' '"' '=' ':' '[' ']' and space.
    [InlineData(
        "postgres://u:p;ss'w\"rd=eq:co[sp] ace@dpg-abc-a/chirpdb",
        "p;ss'w\"rd=eq:co[sp] ace")]
    // Unescaped '@', '/', '?' and '#' inside the password: only the
    // last '@' separates the host, and path/query/fragment markers
    // before it belong to the password.
    [InlineData(
        "postgres://u:p@ss/w?rd#x@dpg-abc-a/chirpdb",
        "p@ss/w?rd#x")]
    [InlineData("postgres://u:p+ss@dpg-abc-a/chirpdb", "p+ss")]
    [InlineData("postgres://u:p%zz@dpg-abc-a/chirpdb", "p%zz")]
    public void PasswordSpecialCharacters_SurviveRoundTrip(string url, string password)
    {
        var builder = ResolveAndRoundTrip(url);
        Assert.Equal("dpg-abc-a", builder.Host);
        Assert.Equal("chirpdb", builder.Database);
        Assert.Equal(password, builder.Password);
    }

    [Theory]
    [InlineData("postgres://u:p@[::1]:5433/chirpdb", "[::1]", 5433)]
    [InlineData("postgres://u:p@[2001:db8::1]/chirpdb", "[2001:db8::1]", 5432)]
    [InlineData("postgres://u:p@db.example.com:6543/chirpdb", "db.example.com", 6543)]
    public void HostForms_Parse(string url, string host, int port)
    {
        var builder = ResolveAndRoundTrip(url);
        Assert.Equal(host, builder.Host);
        Assert.Equal(port, builder.Port);
    }

    [Fact]
    public void MultiHostUrl_KeepsBothHosts()
    {
        var builder = ResolveAndRoundTrip(
            "postgres://u:p@host1.internal:5432,host2.internal:5433/chirpdb");
        Assert.Equal("host1.internal:5432,host2.internal:5433", builder.Host);
        Assert.Equal(5432, builder.Port);
    }

    [Fact]
    public void QueryParameters_KnownMappedUnknownIgnored()
    {
        var builder = ResolveAndRoundTrip(
            "postgres://u:p@db.example.com/chirpdb" +
            "?sslmode=require&channel_binding=require&connect_timeout=5" +
            "&application_name=chirp&unknown_key=zzz&host=evil.example.com");
        Assert.Equal(SslMode.Require, builder.SslMode);
        Assert.Equal(ChannelBinding.Require, builder.ChannelBinding);
        Assert.Equal(5, builder.Timeout);
        Assert.Equal("chirp", builder.ApplicationName);
        // A query "host" must never override the authority host.
        Assert.Equal("db.example.com", builder.Host);
    }

    [Fact]
    public void ConfiguredString_UriForm_IsConverted()
    {
        var resolved = ChirpDatabase.ResolveConnectionString(
            null, "postgres://u:p@dpg-abc-a/chirpdb");
        Assert.NotNull(resolved);
        Assert.Equal("dpg-abc-a", new NpgsqlConnectionStringBuilder(resolved).Host);
    }

    [Fact]
    public void KeywordString_SpecialPassword_RoundTrips()
    {
        var original = new NpgsqlConnectionStringBuilder
        {
            Host = "dpg-abc-a",
            Database = "chirpdb",
            Username = "u",
            Password = "p;ss'w\"rd=eq",
        }.ConnectionString;
        var builder = ResolveAndRoundTrip(original);
        Assert.Equal("dpg-abc-a", builder.Host);
        Assert.Equal("p;ss'w\"rd=eq", builder.Password);
    }

    [Fact]
    public void KeywordString_UriAsHost_IsConverted()
    {
        var builder = ResolveAndRoundTrip(
            "Host=postgres://u:p@dpg-abc-a/chirpdb;Database=chirpdb");
        Assert.Equal("dpg-abc-a", builder.Host);
        Assert.Equal("chirpdb", builder.Database);
    }

    [Theory]
    [InlineData("postgres://u:s3cret@dpg-abc-a:notaport/chirpdb")]
    [InlineData("postgres://u:s3cret@/chirpdb")]
    [InlineData("postgres://u:s3cret@[::1/chirpdb")]
    public void MalformedUrl_ThrowsClearErrorWithoutPassword(string url)
    {
        var ex = Assert.Throws<ArgumentException>(
            () => ChirpDatabase.ResolveConnectionString(url, null));
        Assert.DoesNotContain("s3cret", ex.Message);
    }

    [Fact]
    public void SafeDiagnostic_ShowsShapeNeverPassword()
    {
        const string url =
            "\"postgres://chirp_user:p;ss@word@dpg-abc123-a/chirpdb\"";
        var resolved = ChirpDatabase.ResolveConnectionString(url, null);
        var diagnostic = ChirpDatabase.SafeDiagnostic(url, null, resolved);

        Assert.Contains("source=DATABASE_URL", diagnostic);
        Assert.Contains("scheme=postgres", diagnostic);
        Assert.Contains("host=dpg-abc123-a", diagnostic);
        Assert.Contains("port=5432", diagnostic);
        Assert.Contains("database=chirpdb", diagnostic);
        Assert.Contains("username=chirp_user", diagnostic);
        Assert.Contains("passwordLength=9", diagnostic);
        Assert.Contains("semicolon", diagnostic);
        Assert.Contains("at", diagnostic);
        Assert.Contains("quoted", diagnostic);
        Assert.Contains("keys=[", diagnostic);
        Assert.DoesNotContain("p;ss@word", diagnostic);
        Assert.DoesNotContain("ss@word", diagnostic);
    }

    [Fact]
    public void SafeDiagnostic_NoDatabase()
    {
        var diagnostic = ChirpDatabase.SafeDiagnostic(null, null, null);
        Assert.Contains("source=none", diagnostic);
        Assert.Contains("resolved=none", diagnostic);
    }
}
