using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

record Graph(string[] Roots, List<Package> Order, List<int> Layers)
{
    // Set mode resolves ranges without an inclusive lower bound to the lowest published
    // version that satisfies them, as restore would, and records each such choice.
    public static bool Lenient;
    public static int Parallel = 6;
    public static readonly System.Collections.Concurrent.ConcurrentBag<string> Notes = [];

    public static async Task<Graph> Download(Dictionary<string, string> roots)
    {
        using var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.nuget.org/") };
        var all = new Dictionary<string, Package>();
        var pending = roots.Keys.ToArray();
        while (pending.Length != 0)
        {
            foreach (var batch in pending.Chunk(Parallel))
            {
                foreach (var package in await Task.WhenAll(batch.Select(t => Get(client, t))))
                {
                    if (roots.TryGetValue(package.Target, out var expected) && expected.Length != 0)
                    {
                        var files = ZipFormat.Files(package.Target, ZipFormat.Read(package.Bytes));
                        if (Checksums.PackageFacts(package.Target, package.Bytes, files, false) != expected)
                            throw new InvalidDataException($"Original disagrees with packages.sum: {package.Target}");
                    }
                    all.Add(package.Target, package);
                }
            }
            pending = all.Values.SelectMany(p => p.Dependencies).Except(all.Keys).ToArray();
        }
        var order = new List<Package>();
        var layers = new List<int>();
        while (all.Count > 0)
        {
            var leaves = all.Values.Where(p => !p.Dependencies.Any(all.ContainsKey))
                            .OrderBy(p => p.Target, StringComparer.Ordinal).ToArray();
            if (leaves.Length == 0)
                throw new InvalidDataException("Dependency cycle blocks " + string.Join(", ", all.Keys));
            layers.Add(leaves.Length);
            foreach (var p in leaves)
            {
                order.Add(p);
                all.Remove(p.Target);
            }
        }
        return new(roots.Keys.Order(StringComparer.Ordinal).ToArray(), order, layers);
    }

    static async Task<Package> Get(HttpClient client, string target)
    {
        string path = target.Replace(' ', '/');
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                // REPACK_DOWNLOADS keeps published archives between runs. The catalog check below still applies.
                string? cache = Environment.GetEnvironmentVariable("REPACK_DOWNLOADS");
                string? cached = cache is null ? null : Path.Combine(cache, Package.FileName(target));
                var bytes = cached is not null && File.Exists(cached) ? await File.ReadAllBytesAsync(cached)
                    : await client.GetByteArrayAsync($"v3-flatcontainer/{path}/{Package.FileName(target)}");
                // REPACK_CACHE_VERIFIED=1 trusts the cache, which is written only after the catalog check passed.
                bool verified = cached is not null && File.Exists(cached) && Environment.GetEnvironmentVariable("REPACK_CACHE_VERIFIED") == "1";
                if (!verified)
                {
                    var leaf = await client.GetFromJsonAsync<JsonElement>($"v3/registration5-gz-semver2/{path}.json");
                    string url = leaf.GetProperty("catalogEntry").GetString()!;
                    if (!url.StartsWith("https://api.nuget.org/v3/catalog0/", StringComparison.Ordinal))
                        throw new InvalidDataException(url);
                    var entry = await client.GetFromJsonAsync<JsonElement>(url);
                    if (entry.GetProperty("packageHashAlgorithm").GetString() != "SHA512" ||
                        entry.GetProperty("packageSize").GetInt64() != bytes.Length ||
                        Convert.ToHexStringLower(entry.GetProperty("packageHash").GetBytesFromBase64()) != Checksums.Sha(bytes))
                        throw new InvalidDataException($"Catalog mismatch for {target}");
                }
                if (cached is not null && !File.Exists(cached)) await File.WriteAllBytesAsync(cached, bytes);
                if (!Lenient) return Package.Inspect(target, bytes);
                var chosen = new Dictionary<string, string>();
                static string Key(System.Xml.Linq.XElement d) => $"{d.Attribute("id")!.Value}|{(string?)d.Attribute("version")}";
                foreach (var dep in Package.Read(target, bytes).Dependencies)
                {
                    try { chosen[Key(dep)] = Package.LowerBound(dep); }
                    catch (InvalidDataException)
                    {
                        string id = dep.Attribute("id")!.Value;
                        string text = (string?)dep.Attribute("version") ?? "";
                        var range = text.Length == 0 ? NuGet.Versioning.VersionRange.All : NuGet.Versioning.VersionRange.Parse(text);
                        var list = await client.GetFromJsonAsync<JsonElement>($"v3-flatcontainer/{id.ToLowerInvariant()}/index.json");
                        var lowest = list.GetProperty("versions").EnumerateArray()
                            .Select(v => NuGet.Versioning.NuGetVersion.Parse(v.GetString()!))
                            .Where(range.Satisfies).Min()
                            ?? throw new InvalidDataException($"No version of {id} satisfies '{text}' for {target}");
                        chosen[Key(dep)] = Package.Identity(id, lowest.ToNormalizedString());
                        Notes.Add($"{target}\t{id}\t'{text}'\t{chosen[Key(dep)]}");
                    }
                }
                return Package.Inspect(target, bytes, dep => chosen[Key(dep)]);
            }
            catch (HttpRequestException) when (attempt < 3)
            {
                await Task.Delay(500 * attempt);
            }
        }
    }
}
