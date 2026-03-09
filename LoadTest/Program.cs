// LoadTest — measures throughput and latency of GET /users
//
// Usage:
//   dotnet run --project LoadTest -- [url] [concurrency] [totalRequests]
//
// Defaults:
//   url             = http://localhost:5000/users
//   concurrency     = 100
//   totalRequests   = 1000
//
// Output example:
//   Total Requests  : 1000
//   Total Time      : 4.321 s
//   Requests/sec    : 231.4
//   Average latency : 432.1 ms
//   Min latency     : 120.3 ms
//   Max latency     : 980.7 ms
//   P50 latency     : 410.0 ms
//   P99 latency     : 960.0 ms

using System.Diagnostics;

// ── Configuration ──────────────────────────────────────────────────────────
string url           = args.Length > 0 ? args[0] : "http://localhost:5000/users";
int    concurrency   = args.Length > 1 ? int.Parse(args[1]) : 100;
int    totalRequests = args.Length > 2 ? int.Parse(args[2]) : 1000;

Console.WriteLine($"Target      : {url}");
Console.WriteLine($"Concurrency : {concurrency}");
Console.WriteLine($"Requests    : {totalRequests}");
Console.WriteLine();

// ── HTTP client pool ────────────────────────────────────────────────────────
// A single SocketsHttpHandler is shared across all concurrent requests.
// PooledConnectionLifetime prevents stale connections; the pool size matches
// our concurrency level so no request ever queues for a socket.
using var handler = new SocketsHttpHandler
{
    MaxConnectionsPerServer      = concurrency,
    PooledConnectionLifetime     = TimeSpan.FromMinutes(5),
    PooledConnectionIdleTimeout  = TimeSpan.FromMinutes(2),
    EnableMultipleHttp2Connections = true,
};
using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };

// ── Measurement arrays ──────────────────────────────────────────────────────
var latencies = new long[totalRequests];   // milliseconds per request
int errors    = 0;

// ── Load test ───────────────────────────────────────────────────────────────
var indices = Enumerable.Range(0, totalRequests);
var sw      = Stopwatch.StartNew();

await Parallel.ForEachAsync(indices,
    new ParallelOptions { MaxDegreeOfParallelism = concurrency },
    async (i, ct) =>
    {
        var reqSw = Stopwatch.StartNew();
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseContentRead, ct);
            // Drain the response body so the connection is properly returned to the pool.
            await response.Content.ReadAsByteArrayAsync(ct);
            if (!response.IsSuccessStatusCode)
                Interlocked.Increment(ref errors);
        }
        catch
        {
            Interlocked.Increment(ref errors);
        }
        finally
        {
            reqSw.Stop();
            latencies[i] = reqSw.ElapsedMilliseconds;
        }
    });

sw.Stop();

// ── Statistics ──────────────────────────────────────────────────────────────
Array.Sort(latencies);

double totalSeconds = sw.Elapsed.TotalSeconds;
double rps          = totalRequests / totalSeconds;
double avg          = latencies.Average();
long   min          = latencies[0];
long   max          = latencies[^1];
long   p50          = latencies[(int)(totalRequests * 0.50)];
long   p99          = latencies[(int)(totalRequests * 0.99)];

Console.WriteLine("─── Results ─────────────────────────────");
Console.WriteLine($"Total Requests  : {totalRequests}");
Console.WriteLine($"Errors          : {errors}");
Console.WriteLine($"Total Time      : {totalSeconds:F3} s");
Console.WriteLine($"Requests/sec    : {rps:F1}");
Console.WriteLine($"Average latency : {avg:F1} ms");
Console.WriteLine($"Min latency     : {min} ms");
Console.WriteLine($"Max latency     : {max} ms");
Console.WriteLine($"P50 latency     : {p50} ms");
Console.WriteLine($"P99 latency     : {p99} ms");
Console.WriteLine("─────────────────────────────────────────");

