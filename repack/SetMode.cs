using System.Text;

// Set mode for the restore prototype. Repacks a list of packages and the closure of their
// lower bounds, with a transitive dependencies.sum that records files.sum lines only.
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
        var observations = new Dictionary<string, string>();
        var log = new StringBuilder(Checksums.Header);
        var rows = new StringBuilder("target\toriginal\trepacked\tfiles_sum\tdependencies\ttail\tfits\n");
        await using var server = new RangeCheck();
        await server.Start();
        foreach (var p in graph.Order)
        {
            var under = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var d in p.Dependencies)
            {
                under.Add(d);
                under.UnionWith(closure[d]);
            }
            closure[p.Target] = under;
            var packed = ZipFormat.Pack(p with { Dependencies = under.ToArray() }, options, observations);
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
}
