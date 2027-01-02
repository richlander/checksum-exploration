// Prototype restore client. Fetches, checks and records. It doesn't resolve a graph or
// write project.assets.json. Testing only: point it at the local feed or, for mode B with
// --feed flat and published sums, at nuget.org (read requests only).
//
// client --mode B|C|D|E|F|G|H|seed --base URL --feed repacked|flat --inputs DIR --log LOG.sum
//        --cache DIR --out FILE [--sums PACKAGES.sum] [--generate] [--http 1.1|2] [--parallel N]
//        [--from DIR]   (seed: a complete cache to copy from; --sums-dir SUMS for dependencies.sum)
//        [--whole BYTES] [--rest BYTES] [--fraction F]   (G and H size policy)
// client --mode fetch|sum|verify ...   (NuGet's package folder layout; see Fetch.cs)
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

var opt = new Dictionary<string, string>();
for (int i = 0; i < args.Length; i++)
    opt[args[i].TrimStart('-')] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
string Opt(string k, string? d = null) => opt.TryGetValue(k, out var v) ? v : d ?? throw new ArgumentException($"--{k} required");

string mode = Opt("mode");
if (mode is "fetch" or "sum" or "verify")
{
    Environment.ExitCode = await Fetch.Run(mode, (k, d) => Opt(k, d), opt.ContainsKey);
    return;
}
string inputs = Opt("inputs");
string cache = Path.GetFullPath(Opt("cache"));
var log = Sums.Lines(File.ReadAllText(Opt("log")));
var direct = File.ReadAllLines(Path.Combine(inputs, "direct.txt")).Where(l => l.Length > 0).ToArray();
var ground = File.ReadAllLines(Path.Combine(inputs, "ground.txt")).Where(l => l.Length > 0).ToHashSet();
var selected = JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(Path.Combine(inputs, "files.json")))!;

if (mode == "seed")
{
    Seed.Build(direct, Opt("sums-dir"), Opt("from"), cache);
    return;
}

var run = new Run(Opt("base"), Opt("feed"), cache, Opt("http", "2"), int.Parse(Opt("parallel", "64")),
                  separateMetadata: mode is "D" or "E" or "F" or "G" or "H");
// Size policy for G and H. H fetches an archive whole, with no separate tail, when packages.sum
// says it is no larger than --whole. After a tail, G and H fetch the rest of the archive in one
// request when the rest is no larger than --rest or the selected files are at least --fraction of
// it. Otherwise they fetch the selected files by range.
run.Policy = mode is "G" or "H" ? new(long.Parse(Opt("whole", "262144")), long.Parse(Opt("rest", "262144")),
                                     double.Parse(Opt("fraction", "0.5"), System.Globalization.CultureInfo.InvariantCulture)) : null;
var sw = Stopwatch.StartNew();
run.Clock = sw;
switch (mode)
{
    case "B":
        var sums = Sums.Lines(File.ReadAllText(Opt("sums")));
        bool generate = opt.ContainsKey("generate");
        foreach (var target in sums.Keys.Where(k => !k.Contains('/')))
        {
            // A package already in the cache is skipped when its files.sum has the digest packages.sum names.
            if (run.Cached(target, sums[target + "/files.sum"]["sha512"])) continue;
            run.Spawn(() => run.Full(target, 1, sums[target + "/files.sum"]["sha512"], null,
                                     (long.Parse(sums[target]["size"]), sums[target]["sha512"]), generate));
        }
        break;
    case "C":
        foreach (var d in direct)
            run.Spawn(async () =>
            {
                var tail = await run.Tail(d, 1, Expected(d));
                run.AddLists(d, tail);
                foreach (var line in tail.Lines.Append((d, Expected(d))))
                    if (run.RequestedBody.TryAdd(line.Item1, 0))
                        run.Spawn(() => run.Full(line.Item1, tail.Depth + 1, line.Item2.Sha512, line.Item2.Sha3, null, false));
            });
        break;
    case "H":
        var hsums = Sums.Lines(File.ReadAllText(Opt("sums")));
        foreach (var target in hsums.Keys.Where(k => !k.Contains('/')))
        {
            string digest = hsums[target + "/files.sum"]["sha512"];
            if (run.Cached(target, digest)) continue;
            long size = long.Parse(hsums[target]["size"]);
            if (size <= run.Policy!.Whole)
                run.Spawn(() => run.Full(target, 1, digest, null, (size, hsums[target]["sha512"]), false));
            else
                run.Spawn(async () =>
                {
                    var tail = await run.Tail(target, 1, (digest, null));
                    if (tail.Total != size) throw new InvalidDataException($"Archive size differs from packages.sum for {target}");
                    await run.Body(tail, selected.GetValueOrDefault(target, []));
                });
        }
        break;
    case "D" or "E" or "F" or "G":
        bool partial = mode is "E" or "G";
        foreach (var d in direct)
            run.Spawn(async () =>
            {
                (string, (string Sha512, string? Sha3))[] lines;
                int depth;
                if (mode == "F" && run.InCache(d, out var cachedFiles))
                {
                    // The cache is untrusted: check its files.sum against the expected digest first.
                    run.CacheHits.Add(d);
                    Sums.Check(d, "files.sum", cachedFiles, new() { ["files.sum"] = new(cachedFiles.Length, Expected(d).Sha3, Expected(d).Sha512) });
                    var files = Sums.Files(d, cachedFiles);
                    if (run.HasSet(files["dependencies.sum"].Sha512)) { run.SetHits.Add(d); return; }
                    lines = run.CachedLines(d, files);
                    depth = 0;
                }
                else
                {
                    var tail = await run.Tail(d, 1, Expected(d));
                    run.AddLists(d, tail);
                    run.Spawn(() => run.Body(tail, partial ? selected.GetValueOrDefault(d, []) : null));
                    if (mode == "F" && run.HasSet(tail.DependenciesSha512)) { run.SetHits.Add(d); return; }
                    lines = tail.Lines;
                    depth = tail.Depth;
                }
                foreach (var (t, digest) in lines)
                {
                    if (mode == "F" && run.InCache(t, out _)) { run.CacheHits.Add(t); continue; }
                    if (!run.RequestedTail.TryAdd(t, 0)) continue;
                    run.Spawn(async () =>
                    {
                        var child = await run.Tail(t, depth + 1, digest);
                        await run.Body(child, partial ? selected.GetValueOrDefault(t, []) : null);
                    });
                }
            });
        break;
    default:
        throw new ArgumentException(mode);
}
await run.Done();
sw.Stop();

// Compare with the ground truth. "Covered" means the package is usable: fetched, present in the
// cache, or (in E) its tail was checked and it has no selected files to fetch.
var covered = new HashSet<string>(run.Bodies.Keys);
covered.UnionWith(run.CacheHits);
if (mode is "E" or "G" or "H") covered.UnionWith(run.Tails.Keys.Where(t => selected.GetValueOrDefault(t, []).Length == 0));
if (mode == "F")
    foreach (var d in run.SetHits) covered.UnionWith(Seed.Under(d, run.CachePath));
var fetchedNotUsed = run.Bodies.Keys.Where(t => !ground.Contains(t)).ToArray();
var result = new
{
    mode, http = Opt("http", "2"), http_versions = run.HttpVersions, parallel = int.Parse(Opt("parallel", "64")),
    wall_ms = sw.Elapsed.TotalMilliseconds,
    last_tail_ms = run.LastTail, last_body_ms = run.LastBody,
    requests = run.Requests.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Count()),
    bytes = run.Requests.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Sum(r => r.Bytes)),
    waves = run.Requests.Count == 0 ? 0 : run.Requests.Max(r => r.Depth),
    tails = run.Tails.Count, bodies = run.Bodies.Count,
    tail_misses = run.TailMisses.Count,
    fetched_not_used = fetchedNotUsed.Length,
    fetched_not_used_bytes = run.Requests.Where(r => r.Kind == "body" && !ground.Contains(r.Target)).Sum(r => r.Bytes),
    used_not_fetched = ground.Where(t => !covered.Contains(t)).Order().ToArray(),
    list_versions = run.Listed.Count,
    ids_with_several_versions = run.Listed.GroupBy(t => t.Split(' ')[0]).Count(g => g.Count() > 1),
    cache_hits = run.CacheHits.Distinct().Count(), set_hits = run.SetHits.Count,
    policy_rest = run.WholeRest.Count, policy_ranges = run.Ranged.Count,
    files_checked = run.FilesChecked, files_written = run.FilesWritten,
    errors = run.Errors.Take(50).ToArray(), error_count = run.Errors.Count,
    request_log = run.Requests.OrderBy(r => r.Start).Select(r => new { r.Kind, r.Target, r.Start, r.End, r.Bytes, r.Depth }).ToArray(),
};
File.WriteAllText(Opt("out"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = false }));
Console.WriteLine($"{mode} wall={sw.Elapsed.TotalMilliseconds:F0}ms requests={run.Requests.Count} " +
                  $"bytes={run.Requests.Sum(r => r.Bytes)} waves={result.waves} bodies={run.Bodies.Count} " +
                  $"errors={run.Errors.Count} used_not_fetched={result.used_not_fetched.Length} fetched_not_used={fetchedNotUsed.Length}");
foreach (var e in run.Errors.Take(5)) Console.WriteLine("  " + e);
return;

(string Sha512, string? Sha3) Expected(string target)
{
    // A first restore has no packages.sum. The prototype reads the digest from a local copy
    // of the log in place of a log request.
    var f = log[target + "/files.sum"];
    return (f["sha512"], f.GetValueOrDefault("sha3-512"));
}

record Req(string Kind, string Target, double Start, double End, long Bytes, int Depth);
record Tail(string Target, long Total, long Start, byte[] Suffix, Entry[] Directory,
            Dictionary<string, Sums.Fact> Files, (string, (string Sha512, string? Sha3))[] Lines,
            string DependenciesSha512, int Depth);

sealed class Run
{
    readonly HttpClient meta, body;
    readonly SemaphoreSlim metaGate, bodyGate;
    readonly string baseUrl, feed;
    public readonly string CachePath;
    public Stopwatch Clock = null!;
    public readonly ConcurrentBag<Req> Requests = [];
    public readonly ConcurrentBag<string> Errors = [], TailMisses = [], CacheHits = [], SetHits = [];
    public readonly ConcurrentDictionary<string, int> HttpVersions = new();
    public readonly ConcurrentDictionary<string, byte> RequestedTail = new(), RequestedBody = new(), Tails = new(), Bodies = new();
    public readonly ConcurrentDictionary<string, byte> ListedSet = new();
    public ICollection<string> Listed => ListedSet.Keys;
    public double LastTail, LastBody;
    public record SizePolicy(long Whole, long Rest, double Fraction);
    public SizePolicy? Policy;
    public readonly ConcurrentBag<string> WholeRest = [], Ranged = [];
    public long FilesChecked, FilesWritten;
    int pending;
    readonly TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Run(string baseUrl, string feed, string cache, string http, int parallel, bool separateMetadata)
    {
        this.baseUrl = baseUrl.TrimEnd('/');
        this.feed = feed;
        CachePath = cache;
        var version = http == "1.1" ? HttpVersion.Version11 : HttpVersion.Version20;
        HttpClient Client() => new(new SocketsHttpHandler
        {
            MaxConnectionsPerServer = parallel, EnableMultipleHttp2Connections = false,
            AutomaticDecompression = DecompressionMethods.None, UseProxy = false,
        })
        { DefaultRequestVersion = version, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact, Timeout = TimeSpan.FromMinutes(20) };
        // Metadata gets its own connection and its own gate, so a tail never waits behind a body.
        meta = Client();
        body = separateMetadata ? Client() : meta;
        metaGate = new(parallel);
        bodyGate = separateMetadata ? new(parallel) : metaGate;
    }

    string Url(string target)
    {
        var (id, v) = (target.Split(' ')[0], target.Split(' ')[1]);
        return feed == "repacked" ? $"{baseUrl}/repacked/{id}.{v}.nupkg" : $"{baseUrl}/{id}/{v}/{id}.{v}.nupkg";
    }

    public void Spawn(Func<Task> work)
    {
        Interlocked.Increment(ref pending);
        Task.Run(async () =>
        {
            try { await work(); }
            catch (Exception e) { Errors.Add(e.GetType().Name + ": " + e.Message); }
            finally { if (Interlocked.Decrement(ref pending) == 0) done.TrySetResult(); }
        });
    }

    public Task Done() => Volatile.Read(ref pending) == 0 ? Task.CompletedTask : done.Task;

    async Task<(byte[] Bytes, long Start, long Total)> Get(string kind, string target, int depth, long? from, long? to, long? suffix)
    {
        bool isMeta = kind == "meta";
        var gate = isMeta ? metaGate : bodyGate;
        await gate.WaitAsync();
        double start = Clock.Elapsed.TotalMilliseconds;
        try
        {
            var client = isMeta ? meta : body;
            // SendAsync doesn't apply the client's default version to a request built here, so set it.
            using var request = new HttpRequestMessage(HttpMethod.Get, Url(target))
            { Version = client.DefaultRequestVersion, VersionPolicy = client.DefaultVersionPolicy };
            if (suffix != null) request.Headers.Range = new RangeHeaderValue(null, suffix);
            else if (from != null) request.Headers.Range = new RangeHeaderValue(from, to);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            HttpVersions.AddOrUpdate(response.Version.ToString(), 1, (_, n) => n + 1);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            double end = Clock.Elapsed.TotalMilliseconds;
            Requests.Add(new(kind, target, start, end, bytes.Length, depth));
            var range = response.Content.Headers.ContentRange;
            if (request.Headers.Range == null)
            {
                if (response.StatusCode != HttpStatusCode.OK) throw new HttpRequestException($"{response.StatusCode} {target}");
                return (bytes, 0, bytes.Length);
            }
            if (response.StatusCode != HttpStatusCode.PartialContent || range?.From == null || range.Length == null ||
                range.To - range.From + 1 != bytes.Length)
                throw new HttpRequestException($"Unexpected range response {response.StatusCode} {range} for {target}");
            return (bytes, range.From.Value, range.Length.Value);
        }
        finally { gate.Release(); }
    }

    public async Task Full(string target, int depth, string filesSha512, string? filesSha3, (long Size, string Sha512)? archive, bool generate)
    {
        var (bytes, _, _) = await Get("body", target, depth, null, null, null);
        if (archive is { } a && (bytes.Length != a.Size || Sums.Sha512(bytes) != a.Sha512))
            throw new InvalidDataException($"Archive size or digest mismatch for {target}");
        var entries = Sums.ReadAll(bytes);
        var filesSum = generate ? Sums.Generate(target, entries) : entries["files.sum"];
        if (Sums.Sha512(filesSum) != filesSha512 || (filesSha3 != null && Sums.Sha3(filesSum) != filesSha3))
            throw new InvalidDataException($"files.sum digest mismatch for {target}");
        var files = Sums.Files(target, filesSum);
        CheckAll(target, entries, files);
        Write(target, entries, generate ? null : filesSum);
        Bodies.TryAdd(target, 0);
        LastBody = Math.Max(LastBody, Clock.Elapsed.TotalMilliseconds);
    }

    void CheckAll(string target, Dictionary<string, byte[]> entries, Dictionary<string, Sums.Fact> files)
    {
        int count = 0;
        foreach (var (name, data) in entries)
        {
            if (name == "files.sum") continue;
            Sums.Check(target, name, data, files);
            count++;
        }
        if (count != files.Count) throw new InvalidDataException($"files.sum of {target} lists {files.Count} files, archive has {count}");
        Interlocked.Add(ref FilesChecked, count);
    }

    string Folder(string target) => Path.Combine(CachePath, target.Replace(' ', Path.DirectorySeparatorChar));

    void Write(string target, IEnumerable<KeyValuePair<string, byte[]>> entries, byte[]? filesSum)
    {
        var folder = Folder(target);
        Directory.CreateDirectory(folder);
        int n = 0;
        foreach (var (name, data) in entries)
        {
            if (name.Split('/').Any(s => s is "" or "." or "..")) throw new InvalidDataException($"Unsafe path {target}/{name}");
            var path = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, data);
            n++;
        }
        if (filesSum != null) File.WriteAllBytes(Path.Combine(folder, "files.sum"), filesSum);
        File.WriteAllText(Path.Combine(folder, ".complete"), "");
        Interlocked.Add(ref FilesWritten, n);
    }

    public async Task<Tail> Tail(string target, int depth, (string Sha512, string? Sha3) expected)
    {
        RequestedTail.TryAdd(target, 0);
        var (suffix, start, total) = await Get("meta", target, depth, null, null, 64 * 1024);
        async Task Extend(long offset)
        {
            TailMisses.Add(target);
            depth++;
            var (prefix, _, _) = await Get("meta", target, depth, offset, start - 1, null);
            suffix = [.. prefix, .. suffix];
            start = offset;
        }
        var end = Zip.End(suffix);
        if (end.Offset < start) await Extend(end.Offset);
        var dir = Zip.Directory(suffix, start);
        if (dir.Length < 3 || !dir[^3].Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) ||
            dir[^2].Name != "dependencies.sum" || dir[^1].Name != "files.sum")
            throw new InvalidDataException($"Expected the nuspec, dependencies.sum and files.sum last in {target}");
        if (dir[^3].Offset < start) await Extend(dir[^3].Offset);
        var filesSum = Zip.Extract(dir[^1], suffix, start);
        if (Sums.Sha512(filesSum) != expected.Sha512 || (expected.Sha3 != null && Sums.Sha3(filesSum) != expected.Sha3))
            throw new InvalidDataException($"files.sum digest mismatch for {target}");
        var files = Sums.Files(target, filesSum);
        Sums.Check(target, dir[^3].Name, Zip.Extract(dir[^3], suffix, start), files);
        var deps = Zip.Extract(dir[^2], suffix, start);
        Sums.Check(target, "dependencies.sum", deps, files);
        var lines = Sums.Lines(Encoding.UTF8.GetString(deps))
            .Select(kv => (kv.Key.EndsWith("/files.sum", StringComparison.Ordinal) ? kv.Key[..^10] : throw new InvalidDataException(kv.Key),
                           (kv.Value["sha512"], kv.Value.GetValueOrDefault("sha3-512"))))
            .ToArray();
        Tails.TryAdd(target, 0);
        LastTail = Math.Max(LastTail, Clock.Elapsed.TotalMilliseconds);
        return new(target, total, start, suffix, dir, files, lines, files["dependencies.sum"].Sha512, depth);
    }

    public void AddLists(string owner, Tail tail)
    {
        ListedSet.TryAdd(owner, 0);
        foreach (var (t, _) in tail.Lines) ListedSet.TryAdd(t, 0);
    }

    // D and F fetch the rest of the archive. E fetches only the selected files.
    public async Task Body(Tail tail, string[]? only)
    {
        string target = tail.Target;
        int depth = tail.Depth + 1;
        var byOffset = tail.Directory.OrderBy(e => e.Offset).ToArray();
        long cd = Zip.End(tail.Suffix).Offset;
        if (only != null && Policy != null && tail.Start > 0 && only.Length > 0)
        {
            var wanted = only.ToHashSet(StringComparer.Ordinal);
            long used = byOffset.Select((e, i) => (e, end: i + 1 < byOffset.Length ? byOffset[i + 1].Offset : cd))
                .Where(x => wanted.Contains(x.e.Name) && x.e.Offset < tail.Start)
                .Sum(x => Math.Min(x.end, tail.Start) - x.e.Offset);
            if (tail.Start <= Policy.Rest || used >= Policy.Fraction * tail.Start) { only = null; WholeRest.Add(target); }
            else Ranged.Add(target);
        }
        if (only == null)
        {
            byte[] archive = tail.Suffix;
            if (tail.Start > 0)
            {
                var (head, _, _) = await Get("body", target, depth, 0, tail.Start - 1, null);
                archive = [.. head, .. tail.Suffix];
            }
            var entries = Sums.ReadAll(archive);
            CheckAll(target, entries, tail.Files);
            Write(target, entries, entries["files.sum"]);
        }
        else
        {
            var wanted = only.ToHashSet(StringComparer.Ordinal);
            var chosen = byOffset.Select((e, i) => (e, end: i + 1 < byOffset.Length ? byOffset[i + 1].Offset : cd))
                                 .Where(x => wanted.Contains(x.e.Name)).ToArray();
            foreach (var missing in wanted.Except(chosen.Select(x => x.e.Name)))
                Errors.Add($"E: {target}/{missing} is selected and not in the archive");
            // Coalesce ranges that touch or nearly touch. Bytes already in the tail aren't requested.
            var segments = new List<(long From, long To)>();
            foreach (var (e, end) in chosen)
            {
                long to = Math.Min(end, tail.Start);
                if (e.Offset >= to) continue;
                if (segments.Count > 0 && e.Offset - segments[^1].To <= 1024) segments[^1] = (segments[^1].From, Math.Max(segments[^1].To, to));
                else segments.Add((e.Offset, to));
            }
            var parts = await Task.WhenAll(segments.Select(async s =>
                (s.From, (await Get("body", target, depth, s.From, s.To - 1, null)).Bytes)));
            var written = new List<KeyValuePair<string, byte[]>>();
            foreach (var (e, end) in chosen)
            {
                byte[] data;
                if (e.Offset >= tail.Start) data = Zip.Extract(e, tail.Suffix, tail.Start);
                else
                {
                    var part = parts.First(p => p.From <= e.Offset && e.Offset < p.From + p.Bytes.Length);
                    byte[] span = end <= part.From + part.Bytes.Length ? part.Bytes
                        : [.. part.Bytes, .. tail.Suffix.AsSpan(0, checked((int)(end - tail.Start)))];
                    data = Zip.Extract(e, span, part.From);
                }
                Sums.Check(target, e.Name, data, tail.Files);
                written.Add(new(e.Name, data));
            }
            Interlocked.Add(ref FilesChecked, written.Count);
            var filesSum = Zip.Extract(tail.Directory[^1], tail.Suffix, tail.Start);
            Write(target, written, filesSum);
            if (chosen.Length == 0) return;
        }
        Bodies.TryAdd(target, 0);
        LastBody = Math.Max(LastBody, Clock.Elapsed.TotalMilliseconds);
    }

    public bool InCache(string target, out byte[] filesSum)
    {
        var folder = Folder(target);
        filesSum = [];
        if (!File.Exists(Path.Combine(folder, ".complete"))) return false;
        filesSum = File.ReadAllBytes(Path.Combine(folder, "files.sum"));
        return true;
    }

    public (string, (string Sha512, string? Sha3))[] CachedLines(string target, Dictionary<string, Sums.Fact> files)
    {
        var deps = File.ReadAllBytes(Path.Combine(Folder(target), "dependencies.sum"));
        Sums.Check(target, "dependencies.sum", deps, files);
        return Sums.Lines(Encoding.UTF8.GetString(deps))
            .Select(kv => (kv.Key[..^10], (kv.Value["sha512"], kv.Value.GetValueOrDefault("sha3-512")))).ToArray();
    }

    public bool Cached(string target, string filesSumSha512)
    {
        if (!InCache(target, out var filesSum)) return false;
        if (Sums.Sha512(filesSum) != filesSumSha512) { Errors.Add($"Cached files.sum of {target} doesn't match packages.sum"); return false; }
        CacheHits.Add(target);
        return true;
    }

    public bool HasSet(string dependenciesSha512) => File.Exists(Path.Combine(CachePath, ".sets", dependenciesSha512));
}

static class Seed
{
    // F's starting cache: every other direct reference, in sorted order, with everything under it
    // and a record under the sha512 of its dependencies.sum, taken from the line in files.sum.
    public static void Build(string[] direct, string sumsDir, string from, string into)
    {
        Directory.CreateDirectory(Path.Combine(into, ".sets"));
        var chosen = direct.Order(StringComparer.Ordinal).Where((_, i) => i % 2 == 0).ToArray();
        int packages = 0;
        foreach (var d in chosen)
        {
            var folder = Path.Combine(sumsDir, "packages", d.Replace(' ', '/'));
            var files = Sums.Files(d, File.ReadAllBytes(Path.Combine(folder, "files.sum")));
            var deps = Sums.Lines(File.ReadAllText(Path.Combine(folder, "dependencies.sum"))).Keys.Select(k => k[..^10]);
            var under = deps.Append(d).ToArray();
            foreach (var t in under)
            {
                var src = Path.Combine(from, t.Replace(' ', '/'));
                var dst = Path.Combine(into, t.Replace(' ', '/'));
                if (Directory.Exists(dst)) continue;
                if (!File.Exists(Path.Combine(src, ".complete"))) throw new InvalidDataException($"Seed source lacks {t}");
                Copy(src, dst);
                packages++;
            }
            File.WriteAllText(Path.Combine(into, ".sets", files["dependencies.sum"].Sha512), string.Join("\n", under) + "\n");
        }
        File.WriteAllLines(Path.Combine(into, ".seeded"), chosen);
        Console.WriteLine($"Seeded {chosen.Length} of {direct.Length} direct references, {packages} packages.");
    }

    public static IEnumerable<string> Under(string d, string cache)
    {
        var folder = Path.Combine(cache, d.Replace(' ', '/'));
        var files = Sums.Files(d, File.ReadAllBytes(Path.Combine(folder, "files.sum")));
        var record = Path.Combine(cache, ".sets", files["dependencies.sum"].Sha512);
        return File.ReadAllLines(record).Where(l => l.Length > 0);
    }

    static void Copy(string src, string dst)
    {
        foreach (var dir in Directory.EnumerateDirectories(src, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(src, dst));
        Directory.CreateDirectory(dst);
        foreach (var file in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(src, dst));
    }
}
