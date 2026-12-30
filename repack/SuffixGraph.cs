using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using NuGet.Frameworks;
using NuGet.Versioning;

// The example has literal project references and a single version per package ID.
// Resolve its inclusive lower bounds, without a package index or a lock file.
record SuffixGraph(string Framework, Dictionary<string, string[]> Edges, long Fetched, long Total)
{
    public static async Task<SuffixGraph> Resolve(HttpClient client, string projectPath)
    {
        var project = XElement.Load(projectPath);
        var framework = project.Descendants("TargetFramework").Single().Value;
        var tfm = NuGetFramework.ParseFolder(framework);
        var pending = new Queue<string>();
        foreach (var reference in project.Descendants("PackageReference"))
            pending.Enqueue(Package.Identity(reference.Attribute("Include")!.Value,
                                             reference.Attribute("Version")!.Value));

        var edges = new Dictionary<string, string[]>();
        var ids = new HashSet<string>();
        long fetched = 0, total = 0;
        while (pending.TryDequeue(out var target))
        {
            if (edges.ContainsKey(target)) continue;
            if (!ids.Add(target.Split(' ')[0]))
                throw new InvalidDataException($"Conflicting versions in example graph for {target}");

            using var request = new HttpRequestMessage(HttpMethod.Get, "/graph/" + Package.FileName(target));
            request.Headers.Range = new(null, RangeCheck.SuffixBytes);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            var range = response.Content.Headers.ContentRange;
            if (response.StatusCode != HttpStatusCode.PartialContent || range?.Unit != "bytes" ||
                range.Length is not long length || length <= RangeCheck.SuffixBytes ||
                range.From != length - RangeCheck.SuffixBytes || range.To != length - 1)
                throw new InvalidDataException($"Expected a strict suffix for {target}, got {response.StatusCode} {range}");
            var suffix = await response.Content.ReadAsByteArrayAsync();
            if (suffix.Length != RangeCheck.SuffixBytes) throw new InvalidDataException($"Short response for {target}");
            fetched += suffix.Length;
            total += length;
            var (spec, _) = RangeCheck.Metadata(target, suffix, checked((int)length - suffix.Length));
            var dependencies = Dependencies(target, spec, tfm);
            edges.Add(target, dependencies);
            foreach (var dependency in dependencies) pending.Enqueue(dependency);
        }
        return new(framework, edges, fetched, total);
    }

    static string[] Dependencies(string target, byte[] spec, NuGetFramework tfm)
    {
        var root = XElement.Load(new MemoryStream(spec));
        XNamespace ns = root.Name.Namespace;
        var meta = root.Element(ns + "metadata")!;
        if (Package.Identity(meta.Element(ns + "id")!.Value, meta.Element(ns + "version")!.Value) != target)
            throw new InvalidDataException($"Mismatched nuspec for {target}");
        var deps = meta.Element(ns + "dependencies");
        if (deps == null) return [];
        var groups = deps.Elements(ns + "group").ToDictionary(g =>
            g.Attribute("targetFramework") is XAttribute attr ? NuGetFramework.Parse(attr.Value) : NuGetFramework.AnyFramework);
        if (groups.Count > 0)
        {
            var nearest = new FrameworkReducer().GetNearest(tfm, groups.Keys);
            if (nearest == null) return [];
            deps = groups[nearest];
        }
        return deps.Elements(ns + "dependency").Select(Package.LowerBound).ToArray();
    }

    public void Compare(JsonElement assets)
    {
        var restored = assets.GetProperty("targets").GetProperty(Framework).EnumerateObject()
            .ToDictionary(p => p.Name.ToLowerInvariant().Replace('/', ' '), p => p.Value);
        if (!restored.Keys.ToHashSet().SetEquals(Edges.Keys))
            throw new InvalidDataException("Suffix graph disagrees with SDK package versions");
        foreach (var (target, deps) in Edges)
        {
            var ids = deps.Select(d => d.Split(' ')[0]).ToHashSet();
            var actual = restored[target].TryGetProperty("dependencies", out var children)
                ? children.EnumerateObject().Select(d => d.Name.ToLowerInvariant()) : [];
            if (!ids.SetEquals(actual))
                throw new InvalidDataException($"Suffix graph disagrees with SDK dependencies for {target}");
        }
    }
}
