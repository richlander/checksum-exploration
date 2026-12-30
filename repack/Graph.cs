using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

record Graph(string[] Roots, List<Package> Order, List<int> Layers)
{
    public static async Task<Graph> Download(Dictionary<string, string> roots)
    {
        using var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.nuget.org/") };
        var all = new Dictionary<string, Package>();
        var pending = roots.Keys.ToArray();
        while (pending.Length != 0)
        {
            foreach (var batch in pending.Chunk(6))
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
                var bytes = await client.GetByteArrayAsync($"v3-flatcontainer/{path}/{Package.FileName(target)}");
                var leaf = await client.GetFromJsonAsync<JsonElement>($"v3/registration5-gz-semver2/{path}.json");
                string url = leaf.GetProperty("catalogEntry").GetString()!;
                if (!url.StartsWith("https://api.nuget.org/v3/catalog0/", StringComparison.Ordinal))
                    throw new InvalidDataException(url);
                var entry = await client.GetFromJsonAsync<JsonElement>(url);
                if (entry.GetProperty("packageHashAlgorithm").GetString() != "SHA512" ||
                    entry.GetProperty("packageSize").GetInt64() != bytes.Length ||
                    Convert.ToHexStringLower(entry.GetProperty("packageHash").GetBytesFromBase64()) != Checksums.Sha(bytes))
                    throw new InvalidDataException($"Catalog mismatch for {target}");
                return Package.Inspect(target, bytes);
            }
            catch (HttpRequestException) when (attempt < 3)
            {
                await Task.Delay(500 * attempt);
            }
        }
    }
}
