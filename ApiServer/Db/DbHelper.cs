using Npgsql;

namespace ApiServer.Db;

/// <summary>
/// Provides NpgsqlConnection instances from the configured connection string.
/// Using Npgsql's built-in connection pool avoids the cost of opening a new TCP
/// connection on every request, which is a key contributor to high throughput.
/// </summary>
public static class DbHelper
{
    private static string _connectionString = string.Empty;

    /// <summary>Call once at startup to initialise the connection string.</summary>
    public static void Configure(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <summary>
    /// Opens and returns a new pooled NpgsqlConnection.
    /// The caller must dispose it (preferably with <c>await using</c>) to return it to the pool.
    /// </summary>
    public static async Task<NpgsqlConnection> OpenConnectionAsync(CancellationToken ct = default)
    {
        var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        return conn;
    }
}
