using System.Text.Json;
using Npgsql;

namespace ApiServer.JsonWriter;

/// <summary>
/// Writes a single row from a <see cref="NpgsqlDataReader"/> directly into a
/// <see cref="Utf8JsonWriter"/> without allocating any intermediate objects.
///
/// Why GC is near-zero:
///   • No entity / DTO is created — the data travels straight from the reader
///     buffer to the JSON output buffer.
///   • <see cref="JsonEncodedText"/> pre-encodes field names once at startup,
///     so every call to <c>WritePropertyName</c> copies pre-encoded UTF-8 bytes
///     rather than re-encoding a string on every row.
///   • <see cref="Utf8JsonWriter"/> writes directly to the <c>PipeWriter</c>
///     backing the HTTP response, so there is no intermediate string or byte[].
/// </summary>
public static class UserRowJsonWriter
{
    // Pre-encode JSON property names to UTF-8 once at class-load time.
    // This avoids per-row string→UTF-8 transcoding inside WritePropertyName.
    private static readonly JsonEncodedText Id         = JsonEncodedText.Encode("id");
    private static readonly JsonEncodedText Name       = JsonEncodedText.Encode("name");
    private static readonly JsonEncodedText Age        = JsonEncodedText.Encode("age");
    private static readonly JsonEncodedText Email      = JsonEncodedText.Encode("email");
    private static readonly JsonEncodedText CreatedAt  = JsonEncodedText.Encode("created_at");

    /// <summary>
    /// Write the current row of <paramref name="reader"/> as a JSON object
    /// into <paramref name="writer"/>.  The reader must be positioned on a valid row.
    ///
    /// Column order matches the SELECT list in <c>UserQueries</c>:
    ///   0 id BIGINT, 1 name TEXT, 2 age INT, 3 email TEXT, 4 created_at TIMESTAMP
    ///
    /// Ordinal access (GetInt64(0) etc.) is faster than name-based access
    /// because it skips the column-name hash-lookup on every call.
    /// </summary>
    public static void Write(Utf8JsonWriter writer, NpgsqlDataReader reader)
    {
        writer.WriteStartObject();

        writer.WriteNumber(Id,  reader.GetInt64(0));
        writer.WriteString(Name, reader.IsDBNull(1) ? null : reader.GetString(1));
        writer.WriteNumber(Age, reader.GetInt32(2));
        writer.WriteString(Email, reader.IsDBNull(3) ? null : reader.GetString(3));

        // Write TIMESTAMP as ISO-8601 "yyyy-MM-ddTHH:mm:ss" without allocating a string.
        // GetDateTime returns a struct — no heap allocation.
        if (reader.IsDBNull(4))
            writer.WriteNull(CreatedAt);
        else
            writer.WriteString(CreatedAt, reader.GetDateTime(4));

        writer.WriteEndObject();
    }
}
