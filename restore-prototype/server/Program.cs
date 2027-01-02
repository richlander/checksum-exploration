// Local feed server for the restore prototype. Loopback only. Testing only: the repacked
// feed has published IDs and versions with different bytes.
//
// usage: Server PORT CERT.pem KEY.pem STORE LOG.jsonl
//   STORE/published/flat/<id>/<version>/<id>.<version>.nupkg   published archives
//   STORE/published/lists/<id>.json                              version lists
//   STORE/repacked/<id>.<version>.nupkg                          repacked archives
//   STORE/log/records/<id>/<version>.txt                         modeled log records
//   STORE/variants/<shape>/{repacked,log/records}/...             other dependencies.sum shapes
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Server.Kestrel.Core;

int port = int.Parse(args[0]);
var cert = X509Certificate2.CreateFromPemFile(args[1], args[2]);
string store = Path.GetFullPath(args[3]);
string published = Path.Combine(store, "published");
string repacked = Path.Combine(store, "repacked");

// The empty builder reads no configuration files, so it starts no file watchers.
var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
builder.Services.AddRoutingCore();
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(_ => { });
builder.WebHost.UseKestrel(o =>
{
    o.Limits.Http2.MaxStreamsPerConnection = 256;
    o.Listen(IPAddress.Loopback, port, l =>
    {
        l.Protocols = HttpProtocols.Http1AndHttp2;
        l.UseHttps(cert);
    });
});
var app = builder.Build();

var log = Channel.CreateUnbounded<string>();
var file = new StreamWriter(args[4], append: true) { AutoFlush = false };
var writer = Task.Run(async () =>
{
    await foreach (var line in log.Reader.ReadAllAsync())
    {
        await file.WriteLineAsync(line);
        if (log.Reader.Count == 0) await file.FlushAsync();
    }
});
var clock = System.Diagnostics.Stopwatch.StartNew();
long epoch = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

app.Use(async (context, next) =>
{
    double start = clock.Elapsed.TotalMilliseconds;
    await next();
    double end = clock.Elapsed.TotalMilliseconds;
    if (context.Request.Path.StartsWithSegments("/control")) return;
    log.Writer.TryWrite(JsonSerializer.Serialize(new
    {
        t = epoch + start, d = end - start, proto = context.Request.Protocol,
        conn = context.Connection.Id, path = context.Request.Path.Value,
        range = context.Request.Headers.Range.ToString(), status = context.Response.StatusCode,
        bytes = context.Response.ContentLength ?? -1
    }));
});

app.MapGet("/control/mark/{name}", (string name) =>
{
    log.Writer.TryWrite(JsonSerializer.Serialize(new { mark = name, t = epoch + clock.Elapsed.TotalMilliseconds }));
    return Results.Ok();
});

app.MapGet("/published/v3/index.json", (HttpRequest r) => Results.Json(new Dictionary<string, object>
{
    ["version"] = "3.0.0",
    ["resources"] = new[]
    {
        new Dictionary<string, string>
        {
            ["@id"] = $"https://{r.Host}/published/flat/", ["@type"] = "PackageBaseAddress/3.0.0"
        }
    }
}));

static bool Safe(params string[] parts) =>
    parts.All(p => p.Length > 0 && p == Path.GetFileName(p) && p is not "." and not "..");

app.MapGet("/published/flat/{id}/index.json", (string id) =>
{
    var path = Path.Combine(published, "lists", id + ".json");
    return Safe(id) && File.Exists(path) ? Results.File(path, "application/json") : Results.NotFound();
});

app.MapGet("/published/flat/{id}/{version}/{name}", (string id, string version, string name) =>
{
    var path = Path.Combine(published, "flat", id, version, name);
    return Safe(id, version, name) && File.Exists(path)
        ? Results.File(path, "application/octet-stream", enableRangeProcessing: true) : Results.NotFound();
});

app.MapGet("/repacked/{name}", (string name) =>
{
    var path = Path.Combine(repacked, name);
    return Safe(name) && File.Exists(path)
        ? Results.File(path, "application/octet-stream", enableRangeProcessing: true) : Results.NotFound();
});

// A model of the log's read API. The version list stands in for the package version record, and
// the record holds what a log record would: size and digests of the archive and of files.sum.
//   STORE/log/records/<id>/<version>.txt   nuget-checksum/v1 lines for one package version
app.MapGet("/log/versions/{id}", (string id) =>
{
    var path = Path.Combine(published, "lists", id + ".json");
    return Safe(id) && File.Exists(path) ? Results.File(path, "application/json") : Results.NotFound();
});

app.MapGet("/log/record/{id}/{version}", (string id, string version) =>
{
    var path = Path.Combine(store, "log", "records", id, version + ".txt");
    return Safe(id, version) && File.Exists(path) ? Results.File(path, "text/plain") : Results.NotFound();
});

// Variants of the repacked feed, with other dependencies.sum shapes, under the same routes:
//   STORE/variants/<shape>/repacked/<id>.<version>.nupkg and STORE/variants/<shape>/log/records/...
app.MapGet("/v/{shape}/repacked/{name}", (string shape, string name) =>
{
    var path = Path.Combine(store, "variants", shape, "repacked", name);
    return Safe(shape, name) && File.Exists(path)
        ? Results.File(path, "application/octet-stream", enableRangeProcessing: true) : Results.NotFound();
});

app.MapGet("/v/{shape}/log/versions/{id}", (string shape, string id) =>
{
    var path = Path.Combine(published, "lists", id + ".json");
    return Safe(shape, id) && File.Exists(path) ? Results.File(path, "application/json") : Results.NotFound();
});

app.MapGet("/v/{shape}/log/record/{id}/{version}", (string shape, string id, string version) =>
{
    var path = Path.Combine(store, "variants", shape, "log", "records", id, version + ".txt");
    return Safe(shape, id, version) && File.Exists(path) ? Results.File(path, "text/plain") : Results.NotFound();
});

await app.RunAsync();
log.Writer.Complete();
await writer;
await file.DisposeAsync();
