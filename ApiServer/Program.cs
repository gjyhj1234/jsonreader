// High-performance Minimal API: DbDataReader → Utf8JsonWriter → HTTP Response
// Architecture: no entities, no JsonSerializer, no Dictionary, streaming JSON, near-zero GC
using ApiServer.Db;
using ApiServer.Queries;

var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Initialise connection string once at startup so DbHelper can reuse it.
// Using the Npgsql connection pool (configured via the connection string)
// means we never pay TCP-handshake cost on each request.
var connStr = app.Configuration.GetConnectionString("Default")
              ?? throw new InvalidOperationException("Connection string 'Default' not found.");
DbHelper.Configure(connStr);

// GET /users — stream all users as a JSON array directly from the database reader.
// No entity allocation, no intermediate collection, no full buffering.
app.MapGet("/users", (HttpContext ctx) => UserQueries.WriteUsersJsonAsync(ctx));

app.Run();
