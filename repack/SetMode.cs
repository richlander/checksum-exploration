using System.Text;
using System.Xml.Linq;
using NuGet.Frameworks;

// Set mode for the restore prototype. Repacks a list of packages and the closure of their
// lower bounds. REPACK_DEPS chooses the shape of dependencies.sum, which records files.sum lines only:
//   union      (default) every package under this one, over all of its dependency groups
//   direct     the package's own dependencies, over all of its dependency groups
//   framework  for each dependency group, the packages under it at that group's framework, with lines
//              prefixed "<framework>/"; a dependency's own group is the nearest to that framework
static class SetMode
{
    public static async Task Run(string setFile, string output)
    {
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new IOException($"Choose an empty output directory: {output}");
        var roots = File.ReadAllLines(setFile).Where(l => l.Length > 0)
            .Select(l => l.Split(' ')).ToDictionary(p => Package.Identity(p[0], p[1]), _ => "");
        Graph.Lenient = true;
        Graph.Parallel = 12;
        Console.WriteLine($"Testing only. Never publish a repack. Downloading the lower-bound closure of {roots.Count} packages...");
        var graph = await Graph.Download(roots);
        Console.WriteLine($"{graph.Order.Count} packages, {graph.Layers.Count} layers.");

        var options = new Options(Opc: false, Rename: true, Decode: true);
        var feed = Directory.CreateDirectory(Path.Combine(output, "feed")).FullName;
        var sums = Directory.CreateDirectory(Path.Combine(output, "sums")).FullName;
        var closure = new Dictionary<string, SortedSet<string>>();
        string shape = Environment.GetEnvironmentVariable("REPACK_DEPS") ?? "union";
        if (shape is not ("union" or "direct" or "framework")) throw new ArgumentException($"REPACK_DEPS={shape}");
        Console.WriteLine($"dependencies.sum shape: {shape}");
        var byTarget = graph.Order.ToDictionary(p => p.Target);
        var groups = new Dictionary<string, (NuGetFramework Framework, string[] Deps)[]>();
        var reducer = new FrameworkReducer();
        var underAt = new Dictionary<(string, string), SortedSet<string>>();
        // The packages under target at framework: the nearest group's dependencies and everything under them.
        SortedSet<string> UnderAt(string target, NuGetFramework framework)
        {
            var key = (target, framework.GetShortFolderName());
            if (underAt.TryGetValue(key, out var done)) return done;
            var result = new SortedSet<string>(StringComparer.Ordinal);
            var own = groups[target];
            var nearest = reducer.GetNearest(framework, own.Select(g => g.Framework));
            foreach (var g in own.Where(g => nearest != null && g.Framework.Equals(nearest)))
                foreach (var d in g.Deps) { result.Add(d); result.UnionWith(UnderAt(d, framework)); }
            return underAt[key] = result;
        }
        var observations = new Dictionary<string, string>();
        var log = new StringBuilder(Checksums.Header);
        var rows = new StringBuilder("target\toriginal\trepacked\tfiles_sum\tdependencies\ttail\tfits\n");
        await using var server = new RangeCheck();
        await server.Start();
        foreach (var p in graph.Order)
        {
            groups[p.Target] = Groups(p, byTarget);
            var under = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var d in p.Dependencies)
            {
                under.Add(d);
                under.UnionWith(closure[d]);
            }
            closure[p.Target] = under;
            List<string>? lines = null;
            if (shape == "direct") under = new SortedSet<string>(p.Dependencies, StringComparer.Ordinal);
            else if (shape == "framework")
            {
                lines = [];
                var listed = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var g in groups[p.Target].OrderBy(g => g.Framework.GetShortFolderName(), StringComparer.Ordinal))
                {
                    var set = new SortedSet<string>(StringComparer.Ordinal);
                    foreach (var d in g.Deps) { set.Add(d); set.UnionWith(UnderAt(d, g.Framework)); }
                    string prefix = g.Framework.IsAny ? "any" : g.Framework.GetShortFolderName();
                    foreach (var t in set)
                        lines.Add(string.Concat(observations[t].Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => $"{prefix}/{l}\n")));
                    listed.UnionWith(set);
                }
                under = listed;
            }
            var packed = ZipFormat.Pack(p with { Dependencies = under.ToArray() }, options, observations, lines);
            var ranges = await server.Test(p.Target, packed);
            observations.Add(p.Target, Checksums.Facts(p.Target + "/files.sum", packed.Files, size: false));
            log.Append(Checksums.Facts(p.Target, packed.Archive, size: true, both: false))
               .Append(Checksums.Facts(p.Target + "/files.sum", packed.Files, size: false));
            var path = Directory.CreateDirectory(Path.Combine(sums, "packages", p.Target.Replace(' ', '/'))).FullName;
            File.WriteAllBytes(Path.Combine(path, "files.sum"), packed.Files);
            File.WriteAllBytes(Path.Combine(path, "dependencies.sum"), packed.Dependencies);
            File.WriteAllBytes(Path.Combine(feed, Package.FileName(p.Target)), packed.Archive);
            rows.Append($"{p.Target}\t{p.Bytes.Length}\t{packed.Archive.Length}\t{packed.Files.Length}\t" +
                        $"{under.Count}\t{ranges.Tail}\t{ranges.Fits}\n");
        }
        File.WriteAllText(Path.Combine(sums, "log.sum"), log.ToString());
        File.WriteAllText(Path.Combine(sums, "packages.tsv"), rows.ToString());
        File.WriteAllLines(Path.Combine(sums, "resolutions.tsv"), Graph.Notes.Order(StringComparer.Ordinal));
        Console.WriteLine($"Packed {graph.Order.Count}. Nonstandard ranges resolved: {Graph.Notes.Count}.");
    }

    // The package's dependency groups, with each dependency at the version the closure chose for it.
    static (NuGetFramework Framework, string[] Deps)[] Groups(Package p, Dictionary<string, Package> byTarget)
    {
        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(p.Bytes));
        var spec = zip.Entries.Single(e => e.FullName == p.Nuspec);
        using var stream = spec.Open();
        var root = XElement.Load(stream);
        XNamespace ns = root.Name.Namespace;
        var deps = root.Element(ns + "metadata")!.Element(ns + "dependencies");
        if (deps == null) return [];
        string Resolve(XElement dep)
        {
            try
            {
                var t = Package.LowerBound(dep);
                if (byTarget.ContainsKey(t)) return t;
            }
            catch (InvalidDataException) { }
            string id = dep.Attribute("id")!.Value.ToLowerInvariant();
            return p.Dependencies.First(t => t.Split(' ')[0] == id);
        }
        var result = new List<(NuGetFramework, string[])>();
        var loose = deps.Elements(ns + "dependency").ToArray();
        if (loose.Length > 0) result.Add((NuGetFramework.AnyFramework, loose.Select(Resolve).Distinct().ToArray()));
        foreach (var g in deps.Elements(ns + "group"))
        {
            var tfm = (string?)g.Attribute("targetFramework");
            var framework = string.IsNullOrEmpty(tfm) ? NuGetFramework.AnyFramework : NuGetFramework.Parse(tfm);
            result.Add((framework, g.Elements(ns + "dependency").Select(Resolve).Distinct().ToArray()));
        }
        return result.ToArray();
    }
}
