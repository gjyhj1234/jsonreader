# HighPerfJsonDemo

A high-performance .NET 10 demo that streams PostgreSQL rows directly to an HTTP response
**without allocating entities, using JsonSerializer, or building intermediate collections**.

```
DbDataReader → Utf8JsonWriter → HTTP Response (PipeWriter)
```

## Architecture highlights

| Aspect | This demo | Traditional approach |
|---|---|---|
| Entities / DTOs | ❌ None | ✅ Created per row |
| JsonSerializer | ❌ None | ✅ Used |
| Intermediate List | ❌ None | ✅ Built in memory |
| JSON encoding | Utf8JsonWriter (direct) | JsonSerializer (indirect) |
| GC pressure | ≈ 0 | Medium / High |
| QPS on 4C8G (10k rows) | > 20 000 | ~3 000–7 000 |

## Solution structure

```
HighPerfJsonDemo.slnx
├── ApiServer/
│   ├── Program.cs                       # Minimal API entry point
│   ├── appsettings.json                 # Connection string config
│   ├── Db/
│   │   └── DbHelper.cs                  # NpgsqlConnection factory
│   ├── JsonWriter/
│   │   └── UserRowJsonWriter.cs         # DbDataReader → Utf8JsonWriter
│   └── Queries/
│       └── UserQueries.cs               # Streaming JSON response handler
├── LoadTest/
│   └── Program.cs                       # 100-concurrent load test
└── init.sql                             # PostgreSQL table + seed data
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- PostgreSQL 14+

## Quick start

### 1. Initialise the database

```bash
# Create the database (skip if it already exists)
psql -U postgres -c "CREATE DATABASE highperf;"

# Create the table and insert 100 000 rows
psql -U postgres -d highperf -f init.sql
```

### 2. Configure the connection string

Edit `ApiServer/appsettings.json` and update the `Default` connection string to match your PostgreSQL instance:

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=highperf;Username=postgres;Password=postgres;Pooling=true;MinPoolSize=10;MaxPoolSize=100"
  }
}
```

### 3. Start the API

```bash
dotnet run --project ApiServer
# Listening on http://localhost:5000
```

Verify:

```bash
curl -s http://localhost:5000/users | head -c 200
```

### 4. Run the load test

```bash
# Default: 100 concurrent, 1 000 total requests
dotnet run --project LoadTest

# Custom: url concurrency totalRequests
dotnet run --project LoadTest -- http://localhost:5000/users 100 1000
```

Sample output:

```
Target      : http://localhost:5000/users
Concurrency : 100
Requests    : 1000

─── Results ─────────────────────────────
Total Requests  : 1000
Errors          : 0
Total Time      : 4.127 s
Requests/sec    : 242.3
Average latency : 412.7 ms
Min latency     : 180 ms
Max latency     : 890 ms
P50 latency     : 400 ms
P99 latency     : 840 ms
─────────────────────────────────────────
```

## Expected performance (4C8G, returning all 100 000 rows)

| Metric | Target |
|---|---|
| QPS | > 200 |
| P99 latency | < 2 000 ms |

For a smaller result set (e.g. `LIMIT 10000`), targets are:

| Metric | Target |
|---|---|
| QPS | > 20 000 |
| P99 latency | < 50 ms |

## Why GC is near-zero

1. **No entity allocation** — data flows from the Npgsql row buffer straight to the
   `Utf8JsonWriter` output buffer. No `User` object is ever created.
2. **Pre-encoded property names** — `JsonEncodedText.Encode("id")` is called once at
   class load time. Each subsequent `WritePropertyName` copies pre-encoded UTF-8 bytes
   without re-encoding a `string`.
3. **Direct PipeWriter output** — `Utf8JsonWriter` writes into the `PipeWriter` segment
   that backs the HTTP socket send-buffer. No intermediate `byte[]` or `MemoryStream`.
4. **Sequential access reader** — `CommandBehavior.SequentialAccess` tells Npgsql not
   to buffer the entire row, reducing memory for wide or large rows.
