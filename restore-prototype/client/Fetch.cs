using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Modes for the docker and slow machine experiments. They work on NuGet's own package folder
// layout, so a stock restore can use the result with no network.
//
// client --mode fetch  --sums A.sum[,B.sum...] --base FLAT_URL --packages DIR [--record] [--copy-to DIR]
//                      [--out FILE] [--parallel N] [--http 1.1|2]
//   Fetches every package in packages.sum that isn't already in DIR, checks it (archive size and
//   SHA-512, then every file against the files.sum generated from it, with SHA-512 and SHA3-512,
//   against the digest packages.sum names), and writes it as NuGet does. With --record, DIR keeps
//   a record under the SHA-512 of packages.sum once every package in it is present and checked,
//   and a later fetch of the same list is one lookup.
// client --mode sum    --assets-root DIR --packages DIR --out packages.sum
//   Writes packages.sum for the packages in every project.assets.json under --assets-root.
// client --mode verify --sums packages.sum --packages DIR [--out FILE]
//   Checks that every package in packages.sum is present in DIR and matches it, file by file.
static class Fetch
{
    static long hashTicks, extractTicks;
    static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    public static async Task<int> Run(string mode, Func<string, string?, string> opt, Func<string, bool> has)
    {
        return mode switch
        {
            "fetch" => await Get(opt, has),
            "sum" => Sum(opt),
            "verify" => Verify(opt),
            _ => throw new ArgumentException(mode),
        };
    }

    record Pkg(string Target, string Id, string Version, long Size, string Sha512, string FilesSha512);

    // The union of one or more checksum files (a repo without central package management has one
    // per project). A package listed twice must have the same lines.
    static Pkg[] Parse(IEnumerable<byte[]> files)
    {
        var all = new Dictionary<string, Pkg>(StringComparer.Ordinal);
        foreach (var sums in files)
        {
            var lines = Sums.Lines(Encoding.UTF8.GetString(sums));
            foreach (var t in lines.Keys.Where(k => !k.Contains('/')))
            {
                var parts = t.Split(' ');
                var p = new Pkg(t, parts[0], parts[1], long.Parse(lines[t]["size"]), lines[t]["sha512"], lines[t + "/files.sum"]["sha512"]);
                if (all.TryGetValue(t, out var old) && old != p) throw new InvalidDataException($"Checksum files disagree about {t}");
                all[t] = p;
            }
        }
        return all.Values.OrderBy(p => p.Target, StringComparer.Ordinal).ToArray();
    }

    static byte[][] ReadSums(string list) =>
        list.Split(',', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal).Select(File.ReadAllBytes).ToArray();

    // The record key: the SHA-512 of the checksum file, or for several, of their SHA-512s in order.
    static string SetKey(byte[][] files) =>
        files.Length == 1 ? Sums.Sha512(files[0]) : Sums.Sha512(Encoding.UTF8.GetBytes(string.Join('\n', files.Select(f => Sums.Sha512(f)).Order(StringComparer.Ordinal))));

    static void CopyTree(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }

    static string Folder(string root, Pkg p) => Path.Combine(root, p.Id, p.Version);
    static string Base64(string hex) => Convert.ToBase64String(Convert.FromHexString(hex));

    // The presence check NuGet makes (.nupkg.metadata), plus a comparison of the archive digest NuGet
    // records in .nupkg.sha512 with the one packages.sum names.
    static bool Present(string root, Pkg p)
    {
        var folder = Folder(root, p);
        var sha = Path.Combine(folder, $"{p.Id}.{p.Version}.nupkg.sha512");
        return File.Exists(Path.Combine(folder, ".nupkg.metadata")) && File.Exists(sha) && File.ReadAllText(sha) == Base64(p.Sha512);
    }

    static async Task<int> Get(Func<string, string?, string> opt, Func<string, bool> has)
    {
        var total = Stopwatch.StartNew();
        var sumsFiles = ReadSums(opt("sums", null));
        string root = Path.GetFullPath(opt("packages", null));
        string baseUrl = opt("base", null).TrimEnd('/');
        bool record = has("record");
        string setKey = SetKey(sumsFiles);
        string setPath = Path.Combine(root, ".sets", setKey);

        var sw = Stopwatch.StartNew();
        bool setHit = record && File.Exists(setPath);
        double setLookupMs = sw.Elapsed.TotalMilliseconds;
        var pkgs = Parse(sumsFiles);
        var missing = new List<Pkg>();
        int hits = 0;
        var requests = new ConcurrentBag<(string Target, long Bytes, double Start, double End)>();
        var errors = new ConcurrentBag<string>();
        double lookupMs = 0, downloadMs = 0;
        if (!setHit)
        {
            sw.Restart();
            foreach (var p in pkgs)
                if (Present(root, p)) hits++; else missing.Add(p);
            lookupMs = sw.Elapsed.TotalMilliseconds;

            var version = opt("http", "2") == "1.1" ? HttpVersion.Version11 : HttpVersion.Version20;
            int parallel = int.Parse(opt("parallel", "64"));
            using var http = new HttpClient(new SocketsHttpHandler
            {
                MaxConnectionsPerServer = parallel, AutomaticDecompression = DecompressionMethods.None, UseProxy = false,
            })
            { DefaultRequestVersion = version, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower, Timeout = TimeSpan.FromMinutes(20) };
            var gate = new SemaphoreSlim(parallel);
            sw.Restart();
            await Task.WhenAll(missing.Select(async p =>
            {
                try
                {
                    byte[] bytes;
                    await gate.WaitAsync();
                    double start = sw.Elapsed.TotalMilliseconds;
                    try { bytes = await http.GetByteArrayAsync($"{baseUrl}/{p.Id}/{p.Version}/{p.Id}.{p.Version}.nupkg"); }
                    finally { gate.Release(); }
                    requests.Add((p.Target, bytes.Length, start, sw.Elapsed.TotalMilliseconds));
                    await Task.Run(() => Install(root, p, bytes, baseUrl));
                }
                catch (Exception e) { errors.Add($"{p.Target}: {e.GetType().Name}: {e.Message}"); }
            }));
            downloadMs = sw.Elapsed.TotalMilliseconds;
            if (record && errors.IsEmpty)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(setPath)!);
                File.WriteAllText(setPath, "");
            }
        }
        // --copy-to: copy every listed package from DIR (a cache mount) to where the build needs it.
        double copyMs = 0;
        int copied = 0;
        if (has("copy-to") && errors.IsEmpty)
        {
            sw.Restart();
            string to = Path.GetFullPath(opt("copy-to", null));
            foreach (var p in pkgs)
            {
                var dest = Folder(to, p);
                if (Directory.Exists(dest)) continue;
                CopyTree(Folder(root, p), dest);
                copied++;
            }
            copyMs = sw.Elapsed.TotalMilliseconds;
        }
        var result = new
        {
            mode = "fetch", packages = pkgs.Length, set_hit = setHit, copied, copy_ms = copyMs, cache_hits = hits, fetched = requests.Count,
            requests = requests.Count, bytes = requests.Sum(r => r.Bytes),
            wall_ms = total.Elapsed.TotalMilliseconds, set_lookup_ms = setLookupMs, lookup_ms = lookupMs,
            fetch_ms = downloadMs, hash_ms = Ms(hashTicks), extract_ms = Ms(extractTicks),
            error_count = errors.Count, errors = errors.Take(20).ToArray(),
            request_log = requests.OrderBy(r => r.Start).Select(r => new { r.Target, r.Bytes, r.Start, r.End }).ToArray(),
        };
        if (has("out")) File.WriteAllText(opt("out", null), JsonSerializer.Serialize(result));
        Console.WriteLine($"fetch packages={pkgs.Length} set_hit={setHit} cache_hits={hits} fetched={requests.Count} " +
                          $"bytes={result.bytes} wall={result.wall_ms:F0}ms lookup={lookupMs:F0}ms hash={result.hash_ms:F0}ms " +
                          $"extract={result.extract_ms:F0}ms copied={copied} copy={copyMs:F0}ms errors={errors.Count}");
        foreach (var e in errors.Take(5)) Console.WriteLine("  " + e);
        return errors.IsEmpty ? 0 : 1;
    }

    // NuGet leaves these out of the package folder.
    static readonly JsonSerializerOptions MetadataJson = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static bool PackageFile(string name) =>
        name == "[Content_Types].xml" || name.StartsWith("_rels/", StringComparison.Ordinal) ||
        name.StartsWith("package/", StringComparison.Ordinal) ||
        (!name.Contains('/') && name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));

    // Skipped when NUGET_XMLDOC_MODE=skip, as the SDK images set it. NuGet's rule (PackageFileExtractor):
    // an .xml under lib/ or ref/ with a .dll or .resources.dll of the same name beside it, or, in a
    // language folder, a .dll of the same name in the folder above (ref/net45/fr/X.xml -> ref/net45/X.dll).
    // NuGet builds the list from unescaped names and checks the raw entry name against it, so a file
    // whose name is escaped in the archive (portable-net40%2Bsl5) is never skipped. We do the same.
    static readonly bool skipXmlDocs = string.Equals(Environment.GetEnvironmentVariable("NUGET_XMLDOC_MODE"), "skip", StringComparison.OrdinalIgnoreCase);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Dictionary<string, byte[]>, HashSet<string>> xmlDocs = new();
    static bool XmlDoc(string name, Dictionary<string, byte[]> entries) =>
        skipXmlDocs && xmlDocs.GetValue(entries, XmlDocs).Contains(name);

    static HashSet<string> XmlDocs(Dictionary<string, byte[]> entries)
    {
        var files = entries.Keys.Select(k => Uri.UnescapeDataString(k))
            .Where(f => f.StartsWith("lib/", StringComparison.OrdinalIgnoreCase) || f.StartsWith("ref/", StringComparison.OrdinalIgnoreCase)).ToArray();
        var ignoreCase = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
        var exact = new HashSet<string>(files, StringComparer.Ordinal);
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in files)
        {
            if (!name.EndsWith(".xml", StringComparison.Ordinal)) continue;
            string stem = name[..^4];
            if (ignoreCase.Contains(stem + ".dll") || ignoreCase.Contains(stem + ".resources.dll")) { result.Add(name); continue; }
            int file = name.LastIndexOf('/');
            int dir = file > 0 ? name.LastIndexOf('/', file - 1) : -1;
            if (dir >= 0 && exact.Contains(name[..dir] + name[file..^4] + ".dll")) result.Add(name);
        }
        return result;
    }

    // NuGet's content hash: SHA-512 of the archive, or for a signed archive, of the archive as it
    // would be without the signature entry. It is the contentHash in .nupkg.metadata and the sha512
    // in project.assets.json.
    static string ContentHash(byte[] a)
    {
        int eocd = a.Length - 22;
        while (eocd >= 0 && BitConverter.ToUInt32(a, eocd) != 0x06054b50) eocd--;
        int count = BitConverter.ToUInt16(a, eocd + 10);
        long cdStart = BitConverter.ToUInt32(a, eocd + 16);
        var recs = new List<(long Pos, int HeaderSize, long Local, string Name)>();
        long pos = cdStart;
        for (int i = 0; i < count; i++)
        {
            int n = BitConverter.ToUInt16(a, (int)pos + 28), m = BitConverter.ToUInt16(a, (int)pos + 30), k = BitConverter.ToUInt16(a, (int)pos + 32);
            recs.Add((pos, 46 + n + m + k, BitConverter.ToUInt32(a, (int)pos + 42), Encoding.UTF8.GetString(a, (int)pos + 46, n)));
            pos += 46 + n + m + k;
        }
        int sig = recs.FindIndex(r => r.Name == ".signature.p7s");
        if (sig < 0) return Convert.ToBase64String(SHA512.HashData(a));
        var byLocal = recs.OrderBy(r => r.Local).ToList();
        long EntrySize(long local) { int i = byLocal.FindIndex(r => r.Local == local); return (i + 1 < byLocal.Count ? byLocal[i + 1].Local : cdStart) - local; }
        var s = recs[sig];
        long sigSize = EntrySize(s.Local);
        var rest = byLocal.Where(r => r.Name != ".signature.p7s").ToList();
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
        h.AppendData(a, 0, (int)rest[0].Local);
        foreach (var r in rest) h.AppendData(a, (int)r.Local, (int)EntrySize(r.Local));
        Span<byte> four = stackalloc byte[4];
        foreach (var r in recs.Where(r => r.Name != ".signature.p7s"))
        {
            h.AppendData(a, (int)r.Pos, 42);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(four, (uint)(r.Local > s.Local ? r.Local - sigSize : r.Local));
            h.AppendData(four);
            h.AppendData(a, (int)r.Pos + 46, r.HeaderSize - 46);
        }
        h.AppendData(a, eocd, 8);
        Span<byte> two = stackalloc byte[2];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(two, (ushort)(BitConverter.ToUInt16(a, eocd + 8) - 1)); h.AppendData(two);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(two, (ushort)(BitConverter.ToUInt16(a, eocd + 10) - 1)); h.AppendData(two);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(four, (uint)(BitConverter.ToUInt32(a, eocd + 12) - s.HeaderSize)); h.AppendData(four);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(four, (uint)(cdStart - sigSize)); h.AppendData(four);
        h.AppendData(a, eocd + 20, a.Length - eocd - 20);
        return Convert.ToBase64String(h.GetHashAndReset());
    }

    // NuGet on Unix marks every extracted file executable by its owner (744), whatever the archive
    // says. Tools such as Grpc.Tools' protoc depend on it.
    const UnixFileMode Extracted = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                   UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    static void WriteExtracted(string path, byte[] data)
    {
        File.WriteAllBytes(path, data);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, Extracted);
    }

    static void Install(string root, Pkg p, byte[] archive, string source)
    {
        long t0 = Stopwatch.GetTimestamp();
        if (archive.Length != p.Size || Sums.Sha512(archive) != p.Sha512)
            throw new InvalidDataException("archive size or SHA-512 doesn't match packages.sum");
        long t1 = Stopwatch.GetTimestamp();
        var entries = Sums.ReadAll(archive);
        long t2 = Stopwatch.GetTimestamp();
        // Generating files.sum hashes every file with SHA-512 and SHA3-512.
        var filesSum = Sums.Generate(p.Target, entries);
        if (Sums.Sha512(filesSum) != p.FilesSha512) throw new InvalidDataException("files.sum doesn't match packages.sum");
        long t3 = Stopwatch.GetTimestamp();
        Interlocked.Add(ref hashTicks, (t1 - t0) + (t3 - t2));

        // Write to a scratch folder beside the target and rename it into place, so two fetches that
        // share a folder never see a half-written package.
        var final = Folder(root, p);
        var scratch = Path.Combine(root, p.Id, $".tmp-{p.Version}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(scratch);
        try
        {
            string nuspec = entries.Keys.Single(k => !k.Contains('/') && k.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
            WriteExtracted(Path.Combine(scratch, p.Id + ".nuspec"), entries[nuspec]);
            foreach (var (name, data) in entries)
            {
                if (PackageFile(name) || XmlDoc(name, entries)) continue;
                var rel = Uri.UnescapeDataString(name);
                if (rel.Split('/').Any(s => s is "" or "." or "..")) throw new InvalidDataException($"Unsafe path {name}");
                var path = Path.Combine(scratch, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                WriteExtracted(path, data);
            }
            File.WriteAllBytes(Path.Combine(scratch, $"{p.Id}.{p.Version}.nupkg"), archive);
            File.WriteAllText(Path.Combine(scratch, $"{p.Id}.{p.Version}.nupkg.sha512"), Base64(p.Sha512));
            File.WriteAllText(Path.Combine(scratch, ".nupkg.metadata"),
                JsonSerializer.Serialize(new { version = 2, contentHash = ContentHash(archive), source }, MetadataJson));
            try { Directory.Move(scratch, final); }
            catch (IOException) when (Directory.Exists(final)) { Directory.Delete(scratch, true); }
        }
        catch { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); throw; }
        Interlocked.Add(ref extractTicks, Stopwatch.GetTimestamp() - t3 + (t2 - t1));
    }

    static int Sum(Func<string, string?, string> opt)
    {
        string root = Path.GetFullPath(opt("packages", null));
        var targets = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var assets in Directory.EnumerateFiles(opt("assets-root", null), "project.assets.json", SearchOption.AllDirectories))
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(assets));
            foreach (var lib in doc.RootElement.GetProperty("libraries").EnumerateObject())
                if (lib.Value.GetProperty("type").GetString() == "package")
                    targets.Add(lib.Name.ToLowerInvariant().Replace('/', ' '));
        }
        var sb = new StringBuilder(Sums.Header);
        foreach (var t in targets)
        {
            var (id, v) = (t.Split(' ')[0], t.Split(' ')[1]);
            var archive = File.ReadAllBytes(Path.Combine(root, id, v, $"{id}.{v}.nupkg"));
            var filesSum = Sums.Generate(t, Sums.ReadAll(archive));
            sb.Append($"{t} size:{archive.Length}\n{t} sha512:{Sums.Sha512(archive)}\n{t}/files.sum sha512:{Sums.Sha512(filesSum)}\n");
        }
        File.WriteAllText(opt("out", null), sb.ToString());
        Console.WriteLine($"sum packages={targets.Count}");
        return 0;
    }

    static int Verify(Func<string, string?, string> opt)
    {
        string root = Path.GetFullPath(opt("packages", null));
        var problems = new ConcurrentBag<string>();
        var pkgs = Parse(ReadSums(opt("sums", null)));
        Parallel.ForEach(pkgs, p =>
        {
            var folder = Folder(root, p);
            try
            {
                if (!Present(root, p)) { problems.Add($"{p.Target}: missing or metadata doesn't match"); return; }
                var archive = File.ReadAllBytes(Path.Combine(folder, $"{p.Id}.{p.Version}.nupkg"));
                if (archive.Length != p.Size || Sums.Sha512(archive) != p.Sha512) { problems.Add($"{p.Target}: archive"); return; }
                var entries = Sums.ReadAll(archive);
                if (Sums.Sha512(Sums.Generate(p.Target, entries)) != p.FilesSha512) { problems.Add($"{p.Target}: files.sum"); return; }
                foreach (var (name, data) in entries)
                {
                    if (PackageFile(name) || XmlDoc(name, entries)) continue;
                    var path = Path.Combine(folder, Uri.UnescapeDataString(name));
                    if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(data)) problems.Add($"{p.Target}/{name}: file");
                    else if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) & UnixFileMode.UserExecute) == 0) problems.Add($"{p.Target}/{name}: mode");
                }
            }
            catch (Exception e) { problems.Add($"{p.Target}: {e.Message}"); }
        });
        var result = new { mode = "verify", packages = pkgs.Length, problems = problems.Count, first = problems.Take(20).ToArray() };
        if (opt("out", "") != "") File.WriteAllText(opt("out", null), JsonSerializer.Serialize(result));
        Console.WriteLine($"verify packages={pkgs.Length} problems={problems.Count}");
        foreach (var e in problems.Take(10)) Console.WriteLine("  " + e);
        return problems.IsEmpty ? 0 : 1;
    }
}
