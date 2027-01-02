// First restore with no answer key. NuGet's own RestoreRunner resolves from a dgspec with its real
// rules; a custom FindPackageByIdResource answers it from a modeled log and from package tails:
//   version lists   GET /log/versions/<id>          (one per package ID, as a log lookup)
//   records         GET /log/record/<id>/<version>  (size and digests; one per package version)
//   tails           explicit range over the last --tail bytes, on the metadata connection
//   bodies          the rest of the archive, only for packages restore installs, on the body connection
// With --bodies selected, restore installs a stub archive instead: every path in files.sum, with the nuspec,
// the checksum files and runtime.json real and the rest empty. NuGet's rules need only the names, the nuspec
// and runtime.json to write project.assets.json. The files its targets name (and analyzers/**) are then
// fetched by range, checked against files.sum, and written over the stubs.
// With --published FLAT, it reads published packages from a flat container (nuget.org) with no checksum files and
// no log: version lists from the flat container, the central directory by a suffix range and the nuspec from a
// head range (--head BYTES) at the same time, and the archive digest from the registration leaf and catalog leaf.
// Whole bodies are checked against that digest. Selected files can only be checked against the ZIP CRC-32.
// With --prefetch, each line of a package's dependencies.sum starts its record and tail at once,
// before resolution asks for it; each line is an observer value checked against the record.
//
// usage: FirstRestore --dgspec F --base URL --packages DIR --out JSON [--ground FILE] [--sum FILE]
//                     [--prefetch none|all|framework] [--bodies whole|selected] [--ground-files JSON]
//                     [--keep-assets DIR] [--tail BYTES] [--parallel N] [--verbose] [--published FLAT] [--head BYTES]
//                     [--http 2|1.1]
//        FirstRestore --noop-check PACKAGES.SUM --base URL --out JSON
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using NuGet.Commands;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Frameworks;
using NuGet.Packaging;
using NuGet.Packaging.Core;
using NuGet.ProjectModel;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;
using NuGet.Versioning;

var opt = new Dictionary<string, string>();
for (int i = 0; i < args.Length; i++)
{
    if (!args[i].StartsWith("--")) throw new ArgumentException(args[i]);
    opt[args[i][2..]] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
}
var clock = Stopwatch.StartNew();
if (opt.TryGetValue("noop-check", out var noopSum))
{
    // The checksum-file no-op check: hash packages.sum, compare with the hash the last restore stored, and look up
    // one record in the log. CLI startup and project evaluation aren't in it; they are measured from stock restore.
    var bytes = File.ReadAllBytes(noopSum);
    string hash = Sums.Sha512(bytes);
    string stored = noopSum + ".sha512";
    bool same = File.Exists(stored) && File.ReadAllText(stored) == hash;
    if (!File.Exists(stored)) File.WriteAllText(stored, hash);
    double hashMs = clock.Elapsed.TotalMilliseconds;
    string first = Sums.Lines(Encoding.UTF8.GetString(bytes)).Keys.First(k => !k.Contains('/'));
    using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false })
    { DefaultRequestVersion = HttpVersion.Version20, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower };
    var rec = await http.GetStringAsync($"{opt["base"]}/log/record/{first.Replace(' ', '/')}");
    bool found = Sums.Lines(rec).ContainsKey(first);
    var noop = new { same, found, packages_sum_bytes = bytes.Length, hash_ms = hashMs, total_ms = clock.Elapsed.TotalMilliseconds };
    File.WriteAllText(opt["out"], JsonSerializer.Serialize(noop));
    Console.WriteLine(JsonSerializer.Serialize(noop));
    return same && found ? 0 : 1;
}
var dg = DependencyGraphSpec.Load(opt["dgspec"]);
string packages = Path.GetFullPath(opt["packages"]);
var fetcher = new Fetcher(opt["base"], int.Parse(opt.GetValueOrDefault("parallel", "64")),
    int.Parse(opt.GetValueOrDefault("tail", "65536")), opt.GetValueOrDefault("prefetch", "none"), clock,
    published: opt.ContainsKey("published"), http11: opt.GetValueOrDefault("http", "2") == "1.1")
{
    Selected = opt.GetValueOrDefault("bodies", "whole") == "selected",
    Published = opt.GetValueOrDefault("published")?.TrimEnd('/'),
    HeadBytes = int.Parse(opt.GetValueOrDefault("head", "16384")),
};

// Direct references and central package versions are known before the first request.
foreach (var project in dg.Projects)
{
    project.RestoreMetadata.PackagesPath = packages;
    project.RestoreMetadata.FallbackFolders.Clear();
    foreach (var tf in project.TargetFrameworks)
    {
        fetcher.Frameworks.Add(tf.FrameworkName);
        foreach (var d in tf.Dependencies) fetcher.Reveal(d.Name, 0);
        foreach (var d in tf.DownloadDependencies) fetcher.Reveal(d.Name, 0);
    }
}

// Settings with no sources, so the only source repositories are the ones built for the dgspec's
// sources, and they are built after our resource provider is in the list.
var configDir = Directory.CreateTempSubdirectory("firstrestore-config").FullName;
File.WriteAllText(Path.Combine(configDir, "NuGet.Config"),
    "<?xml version=\"1.0\" encoding=\"utf-8\"?><configuration><packageSources><clear /></packageSources></configuration>");
var settings = Settings.LoadSpecificSettings(configDir, "NuGet.Config");
var sourceProvider = new CachingSourceProvider(new PackageSourceProvider(settings));
// RestoreArgs takes a CachingSourceProvider, whose resource providers are a private list. This is the
// one use of reflection: it puts our FindPackageByIdResource ahead of the built-in ones.
var field = typeof(CachingSourceProvider).GetField("_resourceProviders", BindingFlags.NonPublic | BindingFlags.Instance)
    ?? throw new MissingFieldException("CachingSourceProvider._resourceProviders");
((List<Lazy<INuGetResourceProvider>>)field.GetValue(sourceProvider)!).Insert(0, new(() => new CkProvider(fetcher)));

var log = new RestoreLog(opt.ContainsKey("verbose"));
// The SDK sets up the trust roots it ships before restore verifies signatures; this does the same.
NuGet.Packaging.Signing.X509TrustStore.InitializeForDotNetSdk(log);
using var cacheContext = new SourceCacheContext();
var restoreArgs = new RestoreArgs
{
    CacheContext = cacheContext, Log = log, GlobalPackagesFolder = packages, DisableParallel = false, AllowNoOp = false,
    CachingSourceProvider = sourceProvider,
    PreLoadedRequestProviders = [new DependencyGraphSpecRequestProvider(new RestoreCommandProvidersCache(), dg, settings)],
};
double restoreStart = clock.Elapsed.TotalMilliseconds;
var summaries = await RestoreRunner.RunAsync(restoreArgs);
double restoreMs = clock.Elapsed.TotalMilliseconds - restoreStart;
await fetcher.Drain();

// What restore resolved, from the assets files it wrote.
var resolved = new SortedSet<string>(StringComparer.Ordinal);
var lockFiles = new List<LockFile>();
foreach (var project in dg.Projects.Where(p => dg.Restore.Contains(p.RestoreMetadata.ProjectUniqueName)))
{
    var assets = Path.Combine(project.RestoreMetadata.OutputPath, LockFileFormat.AssetsFileName);
    var lockFile = LockFileUtilities.GetLockFile(assets, NullLogger.Instance)
        ?? throw new InvalidDataException($"No assets file at {assets}");
    lockFiles.Add(lockFile);
    foreach (var lib in lockFile.Libraries.Where(l => l.Type == "package"))
        resolved.Add(Fetcher.Target(lib.Name, lib.Version));
    if (opt.TryGetValue("keep-assets", out var keep))
    {
        Directory.CreateDirectory(keep);
        File.Copy(assets, Path.Combine(keep, project.RestoreMetadata.ProjectName + ".project.assets.json"), true);
    }
}
Dictionary<string, HashSet<string>> selection = [];
double selectedMs = 0;
if (fetcher.Selected)
{
    double selectStart = clock.Elapsed.TotalMilliseconds;
    selection = Fetcher.Selection(lockFiles);
    await fetcher.FetchSelected(selection, packages);
    selectedMs = clock.Elapsed.TotalMilliseconds - selectStart;
}
var reqs = fetcher.Requests.ToArray();
var tails = fetcher.TailTargets.Keys.ToHashSet();
var bodies = fetcher.BodyTargets.Keys.ToHashSet();
var result = new Dictionary<string, object?>
{
    ["success"] = summaries.All(s => s.Success),
    ["wall_ms"] = clock.Elapsed.TotalMilliseconds,
    ["restore_ms"] = restoreMs,
    ["bodies_mode"] = fetcher.Selected ? "selected" : "whole",
    ["selected_fetch_ms"] = selectedMs,
    ["selected_packages"] = fetcher.SelectedTargets.Count,
    ["selected_files"] = selection.Where(kv => fetcher.SelectedTargets.ContainsKey(kv.Key)).Sum(kv => kv.Value.Count),
    ["prefetch"] = fetcher.Prefetch,
    ["tail_request"] = fetcher.TailBytes,
    ["requests"] = reqs.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Count()),
    ["bytes"] = reqs.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Sum(r => r.Bytes)),
    ["waves"] = reqs.Length == 0 ? 0 : reqs.Max(r => r.Wave),
    ["waves_by_kind"] = reqs.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Max(r => r.Wave)),
    ["last_tail_ms"] = reqs.Where(r => r.Kind == "tail").Select(r => r.End).DefaultIfEmpty().Max(),
    ["last_body_ms"] = reqs.Where(r => r.Kind == "body").Select(r => r.End).DefaultIfEmpty().Max(),
    ["resolved"] = resolved.Count,
    ["tails"] = tails.Count,
    ["tails_not_resolved"] = tails.Count(t => !resolved.Contains(t)),
    ["bodies"] = bodies.Count,
    ["bodies_not_resolved"] = bodies.Where(t => !resolved.Contains(t)).Order().ToArray(),
    ["tail_misses"] = fetcher.TailMisses.Count,
    ["nuspec_misses"] = fetcher.NuspecMisses.Count,
    ["throttled"] = fetcher.Throttled,
    ["retries"] = fetcher.RetryNotes.ToArray(),
    ["http_versions"] = fetcher.HttpVersions.ToDictionary(kv => kv.Key, kv => kv.Value),
    ["prefetched"] = fetcher.Prefetched.Count,
    ["observer_checks"] = fetcher.ObserverChecks,
    ["files_checked"] = fetcher.FilesChecked,
    ["errors"] = fetcher.Errors.ToArray(),
    ["problems"] = log.Problems.ToArray(),
};
if (opt.TryGetValue("ground", out var groundPath))
{
    var ground = File.ReadAllLines(groundPath).Where(l => l.Length > 0).ToHashSet();
    result["used_not_resolved"] = ground.Except(resolved).Order().ToArray();
    result["resolved_not_used"] = resolved.Except(ground).Order().ToArray();
    result["bodies_not_used"] = bodies.Except(ground).Count();
}
if (fetcher.Selected && opt.TryGetValue("ground-files", out var groundFilesPath))
{
    // The selection phase 1 took from the stock restore's assets, to compare with the one made here.
    var groundFiles = JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(groundFilesPath))!;
    var mine = selection.SelectMany(kv => kv.Value.Select(f => $"{kv.Key}/{f}")).ToHashSet();
    var theirs = groundFiles.SelectMany(kv => kv.Value.Select(f => $"{kv.Key}/{f}")).ToHashSet();
    result["selected_not_in_ground"] = mine.Except(theirs).Order().ToArray();
    result["ground_not_selected"] = theirs.Except(mine).Order().ToArray();
}
if (opt.TryGetValue("sum", out var sumPath))
{
    // packages.sum: the authority values for every package installed, from the log records.
    var sb = new StringBuilder(Sums.Header);
    foreach (var t in bodies.Order(StringComparer.Ordinal))
    {
        var r = fetcher.RecordOf(t);
        sb.Append($"{t} size:{r.Size}\n{t} sha3-512:{r.Sha3}\n{t} sha512:{r.Sha512}\n")
          .Append($"{t}/files.sum sha3-512:{r.FilesSha3}\n{t}/files.sum sha512:{r.FilesSha512}\n");
    }
    File.WriteAllText(sumPath, sb.ToString());
}
File.WriteAllText(opt["out"], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
File.WriteAllLines(Path.ChangeExtension(opt["out"], ".requests.tsv"),
    reqs.OrderBy(r => r.Start).Select(r => $"{r.Kind}\t{r.Target}\t{r.Start:F1}\t{r.End:F1}\t{r.Bytes}\t{r.Wave}"));
Console.WriteLine($"success={result["success"]} wall={clock.Elapsed.TotalMilliseconds:F0}ms waves={result["waves"]} " +
    $"requests={JsonSerializer.Serialize(result["requests"])} resolved={resolved.Count} tails={tails.Count} bodies={bodies.Count} " +
    $"errors={fetcher.Errors.Count} problems={log.Problems.Count}");
foreach (var e in fetcher.Errors.Take(10)) Console.WriteLine("error: " + e);
foreach (var p in log.Problems.Take(10)) Console.WriteLine("problem: " + p);
return summaries.All(s => s.Success) && fetcher.Errors.IsEmpty ? 0 : 1;

sealed record Req(string Kind, string Target, double Start, double End, long Bytes, int Wave);
sealed record Rec(string Target, long Size, string Sha512, string Sha3, string FilesSha512, string FilesSha3, long FilesSize, int FilesLines, int Wave);
sealed record TailData(string Target, long Start, byte[] Suffix, Entry[] Directory, Dictionary<string, Sums.Fact> Files,
                       byte[] Nuspec, (string Target, string Sha512, string? Sha3, string? Framework)[] Lines, int Wave, byte[]? Head = null);

static class Crc32
{
    static readonly uint[] Table = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    public static uint Of(ReadOnlySpan<byte> data)
    {
        uint c = 0xFFFFFFFF;
        foreach (var b in data) c = Table[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFF;
    }
}

sealed class Fetcher
{
    readonly string baseUrl;
    readonly HttpClient meta, body;
    readonly SemaphoreSlim metaGate, bodyGate;
    readonly Stopwatch clock;
    public readonly int TailBytes;
    public readonly string Prefetch;
    public readonly HashSet<NuGetFramework> Frameworks = [];
    public readonly ConcurrentBag<Req> Requests = [];
    public readonly ConcurrentBag<string> Errors = [];
    public readonly ConcurrentDictionary<string, byte> TailTargets = new(), BodyTargets = new(), TailMisses = new(), Prefetched = new();
    public int ObserverChecks, FilesChecked, Throttled;
    public readonly ConcurrentBag<string> RetryNotes = [];
    public bool Selected;
    public string? Published;
    public int HeadBytes;
    public readonly ConcurrentDictionary<string, byte> NuspecMisses = new();
    public readonly ConcurrentDictionary<string, int> HttpVersions = new();
    readonly ConcurrentDictionary<string, Lazy<Task<(long Size, string Sha512)>>> digests = new();
    HttpClient digestClient = null!;
    readonly ConcurrentDictionary<string, int> reveal = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentDictionary<string, Lazy<Task<(NuGetVersion[] Versions, int Wave)>>> versions = new();
    readonly ConcurrentDictionary<string, Lazy<Task<Rec?>>> records = new();
    readonly ConcurrentDictionary<string, Lazy<Task<TailData?>>> tails = new();
    readonly ConcurrentDictionary<string, Lazy<Task<byte[]>>> bodies = new();
    readonly ConcurrentBag<Task> background = [];
    int maxMetaWave;

    // published: a feed that may offer only HTTP/1.1, so allow a connection per request in flight.
    // http11: ask for HTTP/1.1 only, as stock NuGet does.
    public Fetcher(string baseUrl, int parallel, int tailBytes, string prefetch, Stopwatch clock, bool published = false, bool http11 = false)
    {
        this.baseUrl = baseUrl.TrimEnd('/');
        this.clock = clock;
        TailBytes = tailBytes;
        Prefetch = prefetch;
        HttpClient Client() => new(new SocketsHttpHandler
        {
            // HTTP/2 multiplexes one connection. A server that speaks only HTTP/1.1 needs a connection per request in flight.
            MaxConnectionsPerServer = published || http11 ? parallel : 1, EnableMultipleHttp2Connections = false,
            AutomaticDecompression = DecompressionMethods.None, UseProxy = false,
        })
        {
            // The loopback feed must speak HTTP/2; a published feed may offer only HTTP/1.1.
            DefaultRequestVersion = http11 ? HttpVersion.Version11 : HttpVersion.Version20, Timeout = TimeSpan.FromMinutes(30),
            DefaultVersionPolicy = published && !http11 ? HttpVersionPolicy.RequestVersionOrLower : HttpVersionPolicy.RequestVersionExact,
        };
        // Metadata has its own connection and gate, so a lookup or a tail never waits behind a body.
        meta = Client();
        body = Client();
        digestClient = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, UseProxy = false, MaxConnectionsPerServer = parallel })
        {
            DefaultRequestVersion = http11 ? HttpVersion.Version11 : HttpVersion.Version20,
            DefaultVersionPolicy = http11 ? HttpVersionPolicy.RequestVersionExact : HttpVersionPolicy.RequestVersionOrLower,
        };
        metaGate = new(parallel);
        bodyGate = new(parallel);
    }

    public static string Target(string id, NuGetVersion v) => $"{id.ToLowerInvariant()} {v.ToNormalizedString().ToLowerInvariant()}";

    public void Reveal(string id, int wave) => reveal.AddOrUpdate(id, wave, (_, old) => Math.Min(old, wave));

    int Bump(int wave)
    {
        int seen;
        while (wave > (seen = Volatile.Read(ref maxMetaWave)) && Interlocked.CompareExchange(ref maxMetaWave, wave, seen) != seen) { }
        return wave;
    }

    // A suffix range (from null, to N) asks for the last N bytes; it is used only when the size isn't known.
    async Task<(byte[] Bytes, long From, long Total, HttpStatusCode Status)> Get(string kind, string target, string url, int wave, long? from = null, long? to = null)
    {
        bool isMeta = kind != "body";
        var gate = isMeta ? metaGate : bodyGate;
        for (int attempt = 0; ; attempt++)
        {
            TimeSpan? retry = null;
            await gate.WaitAsync();
            double start = clock.Elapsed.TotalMilliseconds;
            try
            {
              try
              {
                var client = kind == "digest" ? digestClient : isMeta ? meta : body;
                // SendAsync doesn't apply the client's default version to a request built here, so set it.
                using var request = new HttpRequestMessage(HttpMethod.Get, url)
                { Version = client.DefaultRequestVersion, VersionPolicy = client.DefaultVersionPolicy };
                if (from != null || to != null) request.Headers.Range = new RangeHeaderValue(from, to);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                var bytes = await response.Content.ReadAsByteArrayAsync();
                Requests.Add(new(kind, target, start, clock.Elapsed.TotalMilliseconds, bytes.Length, wave));
                HttpVersions.AddOrUpdate(response.Version.ToString(), 1, (_, n) => n + 1);
                if ((int)response.StatusCode is 429 or 503 && attempt < 8)
                {
                    Interlocked.Increment(ref Throttled);
                    retry = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(1 << Math.Min(attempt, 4));
                }
                else
                {
                    if (isMeta) Bump(wave);
                    if (from == null && to == null) return (bytes, 0, bytes.Length, response.StatusCode);
                    var range = response.Content.Headers.ContentRange;
                    // A server that ignores the range answers 200 with the whole archive. That is an error here,
                    // since the request is explicit.
                    if (response.StatusCode != HttpStatusCode.PartialContent || (from != null && range?.From != from) || range?.Length == null ||
                        range.To - range.From + 1 != bytes.Length)
                        throw new HttpRequestException($"Unexpected range response {response.StatusCode} {range} for {target}");
                    return (bytes, range.From!.Value, range.Length.Value, response.StatusCode);
                }
              }
              // A reset stream or a dropped connection is retried, as a real client would, and counted.
              catch (Exception e) when (e is HttpRequestException or IOException && attempt < 3)
              {
                  RetryNotes.Add($"{kind} {target} after {clock.Elapsed.TotalMilliseconds - start:F0} ms: {e.Message}");
                  retry = TimeSpan.FromMilliseconds(100);
              }
            }
            finally { gate.Release(); }
            await Task.Delay(retry.Value);
        }
    }

    int RevealedAt(string id) => reveal.TryGetValue(id, out var w) ? w : Volatile.Read(ref maxMetaWave);

    public Task<(NuGetVersion[] Versions, int Wave)> Versions(string id) => versions.GetOrAdd(id.ToLowerInvariant(), key => new(async () =>
    {
        int wave = RevealedAt(key) + 1;
        var (bytes, _, _, status) = await Get("versions", key, Published != null ? $"{Published}/{key}/index.json" : $"{baseUrl}/log/versions/{key}", wave);
        if (status == HttpStatusCode.NotFound) return ([], wave);
        using var doc = JsonDocument.Parse(bytes);
        return (doc.RootElement.GetProperty("versions").EnumerateArray().Select(v => NuGetVersion.Parse(v.GetString()!)).ToArray(), wave);
    })).Value;

    Task<Rec?> Record(string target, int wave) => records.GetOrAdd(target, t => new(async () =>
    {
        var (id, v) = (t.Split(' ')[0], t.Split(' ')[1]);
        var (bytes, _, _, status) = await Get("record", t, $"{baseUrl}/log/record/{id}/{v}", wave);
        if (status == HttpStatusCode.NotFound) return null;
        var lines = Sums.Lines(Encoding.UTF8.GetString(bytes));
        var p = lines[t];
        var f = lines[t + "/files.sum"];
        return new Rec(t, long.Parse(p["size"]), p["sha512"], p["sha3-512"], f["sha512"], f["sha3-512"], long.Parse(f["size"]), int.Parse(f["lines"]), wave);
    })).Value;

    public Rec RecordOf(string target) => records[target].Value.Result!;

    // Called by restore: the version comes from the version list, so the record waits on it.
    public async Task<TailData?> TailFor(string id, NuGetVersion version)
    {
        var target = Target(id, version);
        if (Published != null)
        {
            var (_, wave) = await Versions(id);
            return await PublishedTail(target, wave + 1);
        }
        if (!tails.ContainsKey(target))
        {
            var (_, listWave) = await Versions(id);
            var rec = await Record(target, listWave + 1);
            if (rec == null) return null;
        }
        return await Tail(target);
    }

    Task<TailData?> Tail(string target) => tails.GetOrAdd(target, t => new(async () =>
    {
        var rec = await records[t].Value;
        if (rec == null) return null;
        int wave = rec.Wave + 1;
        TailTargets.TryAdd(t, 0);
        long start = Math.Max(0, rec.Size - TailBytes);
        var (suffix, _, total, _) = await Get("tail", t, Url(t), wave, start, rec.Size - 1);
        if (total != rec.Size) throw new InvalidDataException($"Archive size {total} doesn't match the record for {t}");
        async Task Extend(long offset)
        {
            // The end record says where the directory starts, so the second request is exact.
            TailMisses.TryAdd(t, 0);
            wave++;
            var (prefix, _, _, _) = await Get("tail", t, Url(t), wave, offset, start - 1);
            suffix = [.. prefix, .. suffix];
            start = offset;
        }
        var end = Zip.End(suffix);
        if (end.Offset < start) await Extend(end.Offset);
        var dir = Zip.Directory(suffix, start);
        if (dir.Length < 3 || !dir[^3].Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) ||
            dir[^2].Name != "dependencies.sum" || dir[^1].Name != "files.sum")
            throw new InvalidDataException($"Expected the nuspec, dependencies.sum and files.sum last in {t}");
        if (dir[^3].Offset < start) await Extend(dir[^3].Offset);
        var filesSum = Zip.Extract(dir[^1], suffix, start);
        if (Sums.Sha512(filesSum) != rec.FilesSha512 || Sums.Sha3(filesSum) != rec.FilesSha3)
            throw new InvalidDataException($"files.sum digest doesn't match the record for {t}");
        var files = Sums.Files(t, filesSum);
        var nuspec = Zip.Extract(dir[^3], suffix, start);
        Sums.Check(t, dir[^3].Name, nuspec, files);
        var deps = Zip.Extract(dir[^2], suffix, start);
        Sums.Check(t, "dependencies.sum", deps, files);
        var lines = ParseDependencies(deps);
        var tail = new TailData(t, start, suffix, dir, files, nuspec, lines, wave);
        foreach (var group in new NuspecReader(new MemoryStream(nuspec)).GetDependencyGroups())
            foreach (var d in group.Packages) Reveal(d.Id, wave);
        if (Prefetch != "none")
        {
            // In the per-framework shape, take the group nearest to each of the project's frameworks.
            HashSet<string>? groups = null;
            if (Prefetch == "framework")
            {
                var reducer = new FrameworkReducer();
                var available = lines.Where(l => l.Framework is not null and not "any").Select(l => l.Framework!).Distinct()
                    .ToDictionary(NuGetFramework.Parse, f => f);
                groups = ["any"];
                foreach (var f in Frameworks)
                    if (reducer.GetNearest(f, available.Keys) is { } near) groups.Add(available[near]);
            }
            foreach (var line in lines)
            {
                if (groups != null && line.Framework != null && !groups.Contains(line.Framework)) continue;
                var (id, v) = (line.Target.Split(' ')[0], line.Target.Split(' ')[1]);
                Reveal(id, wave);
                if (records.ContainsKey(line.Target)) { background.Add(Observe(line)); continue; }
                Prefetched.TryAdd(line.Target, 0);
                background.Add(Task.Run(async () =>
                {
                    await Record(line.Target, wave + 1);
                    await Observe(line);
                    await Tail(line.Target);
                }));
            }
        }
        return tail;
    })).Value;

    // A dependencies.sum line is an observer value. It must agree with the record, which is the authority.
    async Task Observe((string Target, string Sha512, string? Sha3, string? Framework) line)
    {
        var rec = await records[line.Target].Value;
        if (rec == null) { Errors.Add($"dependencies.sum names {line.Target}, which has no record"); return; }
        if (rec.FilesSha512 != line.Sha512 || (line.Sha3 != null && rec.FilesSha3 != line.Sha3))
            Errors.Add($"dependencies.sum line for {line.Target} disagrees with its record");
        if (observed.TryAdd((line.Target, line.Sha512), 0)) Interlocked.Increment(ref ObserverChecks);
    }
    readonly ConcurrentDictionary<(string, string), byte> observed = new();

    // Lines are "<id> <version>/files.sum <algorithm>:<digest>", optionally under a framework group
    // "<framework>/<id> <version>/files.sum ..." in the per-framework shape.
    static (string Target, string Sha512, string? Sha3, string? Framework)[] ParseDependencies(byte[] deps)
    {
        return Sums.Lines(Encoding.UTF8.GetString(deps)).Select(kv =>
        {
            var subject = kv.Key.EndsWith("/files.sum", StringComparison.Ordinal) ? kv.Key[..^10] : throw new InvalidDataException(kv.Key);
            string? framework = null;
            int slash = subject.IndexOf('/');
            if (slash > 0) { framework = subject[..slash]; subject = subject[(slash + 1)..]; }
            return (subject, kv.Value["sha512"], kv.Value.GetValueOrDefault("sha3-512"), framework);
        }).DistinctBy(l => (l.subject, l.framework)).ToArray();
    }

    string Url(string target) => $"{baseUrl}/repacked/{target.Replace(' ', '.')}.nupkg";

    // Called by restore's install step, after the walk: the rest of the archive, checked file by file.
    public Task<byte[]> Body(string target) => bodies.GetOrAdd(target, t => new(async () =>
    {
        var tail = await tails[t].Value ?? throw new InvalidDataException($"No tail for {t}");
        BodyTargets.TryAdd(t, 0);
        if (Selected) return await Stub(tail);
        if (Published != null) return await PublishedBody(tail);
        var rec = RecordOf(t);
        byte[] archive = tail.Suffix;
        if (tail.Start > 0)
        {
            var (head, _, _, _) = await Get("body", t, Url(t), Volatile.Read(ref maxMetaWave) + 1, 0, tail.Start - 1);
            archive = [.. head, .. tail.Suffix];
        }
        if (archive.Length != rec.Size || Sums.Sha512(archive) != rec.Sha512)
            throw new InvalidDataException($"Archive doesn't match the record for {t}");
        var entries = Sums.ReadAll(archive);
        int count = 0;
        foreach (var (name, data) in entries)
        {
            if (name == "files.sum") continue;
            Sums.Check(t, name, data, tail.Files);
            count++;
        }
        if (count != tail.Files.Count) throw new InvalidDataException($"files.sum of {t} lists {tail.Files.Count} files, archive has {count}");
        Interlocked.Add(ref FilesChecked, count);
        return archive;
    })).Value;

    // The archive restore installs in selected mode. Only the names are right, except for the nuspec, the checksum
    // files and runtime.json, which restore reads.
    async Task<byte[]> Stub(TailData tail)
    {
        var real = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        if (Published == null) real["files.sum"] = Zip.Extract(tail.Directory[^1], tail.Suffix, tail.Start);
        string nuspecName = Published == null ? tail.Directory[^3].Name : NuspecEntry(tail.Directory).Name;
        real[nuspecName] = tail.Nuspec;
        var readByRestore = tail.Files.Keys.Where(n => n == "runtime.json" || n == "dependencies.sum");
        foreach (var (name, data) in await Files(tail, readByRestore)) real[name] = data;
        var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            // An empty signature would read as a broken one, so a published stub has none: it can't be verified.
            foreach (var name in Published == null ? tail.Files.Keys.Append("files.sum") : tail.Files.Keys.Where(n => n != ".signature.p7s"))
            {
                var entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.NoCompression);
                if (real.TryGetValue(name, out var data)) { using var s = entry.Open(); s.Write(data); }
            }
        }
        return ms.ToArray();
    }

    // Fetches the named files of a package by range, coalescing ranges that touch or nearly touch. Bytes already in
    // the tail aren't requested. Every file is checked against files.sum.
    async Task<Dictionary<string, byte[]>> Files(TailData tail, IEnumerable<string> names)
    {
        string t = tail.Target;
        var wanted = names.ToHashSet(StringComparer.Ordinal);
        long cd = Zip.End(tail.Suffix).Offset;
        var byOffset = tail.Directory.OrderBy(e => e.Offset).ToArray();
        var chosen = byOffset.Select((e, i) => (e, end: i + 1 < byOffset.Length ? byOffset[i + 1].Offset : cd))
                             .Where(x => wanted.Contains(x.e.Name)).ToArray();
        foreach (var missing in wanted.Except(chosen.Select(x => x.e.Name)))
            throw new InvalidDataException($"{t}/{missing} is selected and not in the archive");
        var segments = new List<(long From, long To)>();
        long head = tail.Head?.Length ?? 0;
        foreach (var (e, end) in chosen)
        {
            long to = Math.Min(end, tail.Start);
            if (e.Offset >= to || end <= head) continue;
            if (segments.Count > 0 && e.Offset - segments[^1].To <= 1024) segments[^1] = (segments[^1].From, Math.Max(segments[^1].To, to));
            else segments.Add((e.Offset, to));
        }
        int wave = Volatile.Read(ref maxMetaWave) + 1;
        string url = Published != null ? PublishedUrl(t) : Url(t);
        var parts = await Task.WhenAll(segments.Select(async s => (s.From, (await Get("body", t, url, wave, s.From, s.To - 1)).Bytes)));
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (e, end) in chosen)
        {
            byte[] data;
            if (e.Offset >= tail.Start) data = Zip.Extract(e, tail.Suffix, tail.Start);
            else if (end <= head) data = Zip.Extract(e, tail.Head, 0);
            else
            {
                var part = parts.First(p => p.From <= e.Offset && e.Offset < p.From + p.Bytes.Length);
                byte[] span = end <= part.From + part.Bytes.Length ? part.Bytes
                    : [.. part.Bytes, .. tail.Suffix.AsSpan(0, checked((int)(end - tail.Start)))];
                data = Zip.Extract(e, span, part.From);
            }
            if (Published == null) Sums.Check(t, e.Name, data, tail.Files);
            else if (data.Length != e.Size || Crc32.Of(data) != e.Crc) throw new InvalidDataException($"CRC-32 mismatch for {t}/{e.Name}");
            result[e.Name] = data;
        }
        Interlocked.Add(ref FilesChecked, result.Count);
        return result;
    }

    // The files restore selected, from the assets files it wrote: what phase 1 took from the stock restore's
    // assets (scripts/ground.py), so the two can be compared.
    public static Dictionary<string, HashSet<string>> Selection(IEnumerable<LockFile> lockFiles)
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var lockFile in lockFiles)
        {
            var libraries = lockFile.Libraries.ToDictionary(l => (l.Name, l.Version));
            foreach (var lib in lockFile.Targets.SelectMany(g => g.Libraries).Where(l => l.Type == "package"))
            {
                var chosen = result.TryGetValue(Target(lib.Name!, lib.Version!), out var c) ? c : result[Target(lib.Name!, lib.Version!)] = new(StringComparer.Ordinal);
                IEnumerable<LockFileItem> items = [.. lib.CompileTimeAssemblies, .. lib.RuntimeAssemblies, .. lib.ResourceAssemblies,
                    .. lib.NativeLibraries, .. lib.Build, .. lib.BuildMultiTargeting, .. lib.ContentFiles, .. lib.RuntimeTargets, .. lib.EmbedAssemblies];
                foreach (var item in items)
                {
                    if (item.Path.EndsWith("_._", StringComparison.Ordinal)) continue;
                    chosen.Add(item.Path);
                    if (item.Properties.TryGetValue("related", out var related))
                        foreach (var ext in related.Split(';', StringSplitOptions.RemoveEmptyEntries))
                            chosen.Add(item.Path[..item.Path.LastIndexOf('.')] + ext);
                }
                chosen.UnionWith(libraries[(lib.Name!, lib.Version!)].Files.Where(f => f.StartsWith("analyzers/", StringComparison.Ordinal)));
            }
        }
        return result;
    }

    public readonly ConcurrentDictionary<string, byte> SelectedTargets = new();

    // Fetches the selected files and writes them over the stubs restore extracted.
    public async Task FetchSelected(Dictionary<string, HashSet<string>> selection, string packagesPath)
    {
        var resolver = new VersionFolderPathResolver(packagesPath);
        // Only packages restore installed in this run; the rest were in the packages folder already.
        await Task.WhenAll(selection.Where(kv => kv.Value.Count > 0 && BodyTargets.ContainsKey(kv.Key)).Select(async kv =>
        {
            try
            {
                var tail = await tails[kv.Key].Value ?? throw new InvalidDataException($"No tail for {kv.Key}");
                SelectedTargets.TryAdd(kv.Key, 0);
                var (id, v) = (kv.Key.Split(' ')[0], NuGetVersion.Parse(kv.Key.Split(' ')[1]));
                string folder = resolver.GetInstallPath(id, v);
                foreach (var (name, data) in await Files(tail, kv.Value))
                {
                    string path = Path.Combine(folder, name);
                    if (!File.Exists(path)) throw new InvalidDataException($"Restore didn't extract {kv.Key}/{name}");
                    await File.WriteAllBytesAsync(path, data);
                }
            }
            catch (Exception e) { Errors.Add($"{kv.Key} selected: {e.Message}"); }
        }));
    }

    static Entry NuspecEntry(Entry[] dir) =>
        dir.Single(e => !e.Name.Contains('/') && e.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));

    string PublishedUrl(string t)
    {
        var (id, v) = (t.Split(' ')[0], t.Split(' ')[1]);
        return $"{Published}/{id}/{v}/{id}.{v}.nupkg";
    }

    // The archive digest of a published package, from its registration leaf and catalog leaf. It stands in for a log
    // record; restore today doesn't fetch it.
    Task<(long Size, string Sha512)> Digest(string t, int wave) => digests.GetOrAdd(t, _ => new(async () =>
    {
        var (id, v) = (t.Split(' ')[0], t.Split(' ')[1]);
        var root = Published!;
        root = root[..root.LastIndexOf('/')];
        var (leaf, _, _, _) = await Get("digest", t, $"{root}/v3/registration5-gz-semver2/{id}/{v}.json", wave);
        string catalog = JsonDocument.Parse(leaf).RootElement.GetProperty("catalogEntry").GetString()!;
        if (!catalog.StartsWith(root + "/v3/catalog0/", StringComparison.Ordinal)) throw new InvalidDataException(catalog);
        var (entry, _, _, _) = await Get("digest", t, catalog, wave + 1);
        var e = JsonDocument.Parse(entry).RootElement;
        if (e.GetProperty("packageHashAlgorithm").GetString() != "SHA512") throw new InvalidDataException($"Hash algorithm for {t}");
        return (e.GetProperty("packageSize").GetInt64(), Convert.ToHexStringLower(e.GetProperty("packageHash").GetBytesFromBase64()));
    })).Value;

    // The central directory by a suffix range and the nuspec by a head range, sent together. Published archives
    // usually carry the nuspec first. A miss costs one exact request.
    Task<TailData?> PublishedTail(string t, int wave) => tails.GetOrAdd(t, _ => new(async () =>
    {
        TailTargets.TryAdd(t, 0);
        string url = PublishedUrl(t);
        background.Add(Digest(t, wave));
        var headTask = Get("tail", t, url, wave, 0, HeadBytes - 1);
        var (suffix, start, total, _) = await Get("tail", t, url, wave, null, TailBytes);
        var (head, _, _, _) = await headTask;
        int w = wave;
        var end = Zip.End(suffix);
        if (end.Offset < start)
        {
            TailMisses.TryAdd(t, 0);
            var (prefix, _, _, _) = await Get("tail", t, url, ++w, end.Offset, start - 1);
            suffix = [.. prefix, .. suffix];
            start = end.Offset;
        }
        var dir = Zip.Directory(suffix, start, allowDescriptors: true);
        var byOffset = dir.OrderBy(e => e.Offset).ToArray();
        var n = NuspecEntry(dir);
        int i = Array.IndexOf(byOffset, n);
        long nEnd = i + 1 < byOffset.Length ? byOffset[i + 1].Offset : end.Offset;
        byte[] nuspec;
        if (nEnd <= head.Length) nuspec = Zip.Extract(n, head, 0);
        else if (n.Offset >= start) nuspec = Zip.Extract(n, suffix, start);
        else
        {
            NuspecMisses.TryAdd(t, 0);
            var (bytes, _, _, _) = await Get("tail", t, url, ++w, n.Offset, nEnd - 1);
            nuspec = Zip.Extract(n, bytes, n.Offset);
        }
        if (Crc32.Of(nuspec) != n.Crc) throw new InvalidDataException($"CRC-32 mismatch for {t} nuspec");
        // Names and sizes only: there is no files.sum, so nothing here is a digest.
        var files = dir.Where(e => !e.Name.EndsWith('/')).DistinctBy(e => e.Name)
                       .ToDictionary(e => e.Name, e => new Sums.Fact(e.Size, null, ""), StringComparer.Ordinal);
        foreach (var group in new NuspecReader(new MemoryStream(nuspec)).GetDependencyGroups())
            foreach (var d in group.Packages) Reveal(d.Id, w);
        return new TailData(t, start, suffix, dir, files, nuspec, [], w, head);
    })).Value;

    // The rest of a published archive, between the head and the tail, checked against the catalog digest.
    async Task<byte[]> PublishedBody(TailData tail)
    {
        string t = tail.Target;
        var head = tail.Head!;
        byte[] archive;
        if (head.Length >= tail.Start) archive = [.. head.AsSpan(0, checked((int)tail.Start)), .. tail.Suffix];
        else
        {
            var (middle, _, _, _) = await Get("body", t, PublishedUrl(t), Volatile.Read(ref maxMetaWave) + 1, head.Length, tail.Start - 1);
            archive = [.. head, .. middle, .. tail.Suffix];
        }
        var (size, sha512) = await Digest(t, 0);
        if (archive.Length != size || Sums.Sha512(archive) != sha512)
            throw new InvalidDataException($"Archive doesn't match the catalog digest for {t}");
        return archive;
    }

    public async Task Drain()
    {
        foreach (var t in background)
        {
            try { await t; } catch (Exception e) { Errors.Add($"prefetch: {e.Message}"); }
        }
    }
}

sealed class CkResource(Fetcher fetcher, string source) : FindPackageByIdResource
{
    public override async Task<IEnumerable<NuGetVersion>> GetAllVersionsAsync(string id, SourceCacheContext cacheContext, ILogger logger, CancellationToken token)
        => (await fetcher.Versions(id)).Versions;

    public override async Task<FindPackageByIdDependencyInfo?> GetDependencyInfoAsync(string id, NuGetVersion version, SourceCacheContext cacheContext, ILogger logger, CancellationToken token)
    {
        try
        {
            var tail = await fetcher.TailFor(id, version);
            if (tail == null) return null;
            var reader = new NuspecReader(new MemoryStream(tail.Nuspec));
            return GetDependencyInfo(reader);
        }
        catch (Exception e) { fetcher.Errors.Add($"{id} {version}: {e.Message}"); throw; }
    }

    public override async Task<bool> CopyNupkgToStreamAsync(string id, NuGetVersion version, Stream destination, SourceCacheContext cacheContext, ILogger logger, CancellationToken token)
    {
        try
        {
            var bytes = await fetcher.Body(Fetcher.Target(id, version));
            await destination.WriteAsync(bytes, token);
            return true;
        }
        catch (Exception e) { fetcher.Errors.Add($"{id} {version} body: {e.Message}"); throw; }
    }

    public override Task<IPackageDownloader?> GetPackageDownloaderAsync(PackageIdentity packageIdentity, SourceCacheContext cacheContext, ILogger logger, CancellationToken token)
        => Task.FromResult<IPackageDownloader?>(new RemotePackageArchiveDownloader(source, this, packageIdentity, cacheContext, logger));

    public override async Task<bool> DoesPackageExistAsync(string id, NuGetVersion version, SourceCacheContext cacheContext, ILogger logger, CancellationToken token)
        => (await fetcher.Versions(id)).Versions.Contains(version);
}

sealed class CkProvider(Fetcher fetcher) : ResourceProvider(typeof(FindPackageByIdResource), nameof(CkProvider), NuGetResourceProviderPositions.First)
{
    public override Task<Tuple<bool, INuGetResource?>> TryCreate(SourceRepository source, CancellationToken token)
        => Task.FromResult(Tuple.Create(true, (INuGetResource?)new CkResource(fetcher, source.PackageSource.Source)));
}

sealed class RestoreLog(bool verbose) : LoggerBase
{
    public readonly ConcurrentBag<string> Problems = [];
    public override void Log(ILogMessage message)
    {
        if (message.Level >= LogLevel.Warning) Problems.Add($"{message.Level} {message.Code} {message.Message}");
        if (verbose || message.Level >= LogLevel.Warning) Console.Error.WriteLine(message.Message);
    }
    public override Task LogAsync(ILogMessage message) { Log(message); return Task.CompletedTask; }
}
