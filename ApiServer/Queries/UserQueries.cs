using System.IO.Pipelines;
using System.Text.Json;
using ApiServer.Db;
using ApiServer.JsonWriter;

namespace ApiServer.Queries;

/// <summary>
/// Handles the GET /users endpoint by streaming a JSON array of all users
/// directly from PostgreSQL to the HTTP response body.
///
/// Data flow:
///   NpgsqlDataReader  →  Utf8JsonWriter  →  PipeWriter (HTTP response body)
///
/// No entities, no List&lt;T&gt;, no Dictionary, no JsonSerializer.
/// The only heap allocation per request is the Utf8JsonWriter wrapper itself
/// (which holds a reference to the existing PipeWriter buffer — no extra byte[]).
/// </summary>
public static class UserQueries
{
    private const string SelectSql =
        "SELECT id, name, age, email, created_at FROM users ORDER BY id";

    public static async Task WriteUsersJsonAsync(HttpContext ctx)
    {
        ctx.Response.ContentType = "application/json; charset=utf-8";

        // Response.BodyWriter is a PipeWriter backed by the socket send-buffer.
        // Utf8JsonWriter writes UTF-8 directly into that buffer — zero copies.
        var pipeWriter = ctx.Response.BodyWriter;

        // SkipValidation=true removes the structural-correctness checks inside
        // Utf8JsonWriter (balanced braces, property names before values, etc.).
        // Safe to use here because we fully control the write sequence.
        var jsonOptions = new JsonWriterOptions { SkipValidation = true };

        // await using ensures Dispose is called even on exception, which flushes
        // the internal buffer and releases the ArrayPool segment back to the pool.
        await using var writer = new Utf8JsonWriter(pipeWriter, jsonOptions);

        writer.WriteStartArray();

        await using var conn = await DbHelper.OpenConnectionAsync(ctx.RequestAborted);
        await using var cmd  = conn.CreateCommand();
        cmd.CommandText = SelectSql;

        // CommandBehavior.SequentialAccess: Npgsql reads column data in order
        // without buffering the entire row — lower memory for wide/large rows.
        await using var reader = await cmd.ExecuteReaderAsync(
            System.Data.CommandBehavior.SequentialAccess, ctx.RequestAborted);

        while (await reader.ReadAsync(ctx.RequestAborted))
        {
            UserRowJsonWriter.Write(writer, reader);
        }

        writer.WriteEndArray();

        // Flush the Utf8JsonWriter's internal segment into the PipeWriter...
        await writer.FlushAsync(ctx.RequestAborted);
        // ...then flush the PipeWriter to the network.
        await pipeWriter.FlushAsync(ctx.RequestAborted);
    }
}
