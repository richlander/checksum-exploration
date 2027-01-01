if (args.Length < 3 || args.Contains("--help"))
{
    Console.WriteLine("""
        Run from the repository root.
        dotnet run --project repack -- (ID VERSION | --project packages.sum) OUTPUT
            (--matrix | --opc keep|drop --nuspec keep|rename --percent keep|decode)
            [--check-example] [--keep-archives]
        dotnet run --project repack -- --set SET_FILE OUTPUT
            Restore prototype: repack each "id version" line and its lower-bound closure,
            with a transitive dependencies.sum of files.sum lines.
        Testing only. Never publish these archives or restore them into your normal cache.
        """);
    return;
}

if (args[0] == "--set")
{
    await SetMode.Run(args[1], Path.GetFullPath(args[2]));
    return;
}

var roots = args[0] == "--project" ? Checksums.ReadProject(args[1]) :
    new Dictionary<string, string> { [Package.Identity(args[0], args[1])] = "" };
string output = Path.GetFullPath(args[2]);
var flags = args.Skip(3).ToList();
bool matrix = flags.Remove("--matrix");
bool example = flags.Remove("--check-example");
bool keep = flags.Remove("--keep-archives");
bool[] Values(string name, string yes, string no)
{
    if (matrix) return [true, false];
    int pos = flags.IndexOf(name);
    if (pos < 0 || pos + 1 == flags.Count || (flags[pos + 1] != yes && flags[pos + 1] != no))
        throw new ArgumentException($"Choose {name} {yes}|{no}");
    var value = flags[pos + 1] == yes;
    flags.RemoveRange(pos, 2);
    return [value];
}
var opc = Values("--opc", "keep", "drop");
var rename = Values("--nuspec", "rename", "keep");
var decode = Values("--percent", "decode", "keep");
if (flags.Count != 0) throw new ArgumentException(string.Join(" ", flags));
if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
    throw new IOException($"Choose an empty output directory: {output}");
Console.WriteLine("Testing only. Never publish a repack. Downloading published dependency closure...");
var graph = await Graph.Download(roots);
Console.WriteLine($"{graph.Order.Count} packages, {graph.Layers.Count} layers.");
foreach (var p in graph.Order)
{
    if (p.Nuspec != p.Nuspec.ToLowerInvariant()) Console.WriteLine($"{p.Target}: mixed case {p.Nuspec}");
    foreach (var name in p.Escapes) Console.WriteLine($"{p.Target}: percent in {name}");
}

Directory.CreateDirectory(output);
var temp = Directory.CreateTempSubdirectory("repack-").FullName;
try
{
    await using var server = new RangeCheck();
    await server.Start();
    var report = new Report(graph);
    if (example) await Client.Prepare(temp);
    foreach (bool o in opc)
    foreach (bool n in rename)
    foreach (bool d in decode)
    {
        var options = new Options(o, n, d);
        Console.WriteLine(options.Label);
        var sums = Directory.CreateDirectory(Path.Combine(output, options.Label)).FullName;
        var feed = Directory.CreateDirectory(Path.Combine(keep ? output : temp, "feeds", options.Label)).FullName;
        var observations = new Dictionary<string, string>();
        var project = new Dictionary<string, string>();
        var rows = new List<Row>();
        foreach (var p in graph.Order)
        {
            var packed = ZipFormat.Pack(p, options, observations);
            var ranges = await server.Test(p.Target, packed);
            observations.Add(p.Target, Checksums.PackageFacts(p.Target, packed.Archive, packed.Files, true));
            if (roots.ContainsKey(p.Target))
                project.Add(p.Target, Checksums.PackageFacts(p.Target, packed.Archive, packed.Files, false));
            var path = Directory.CreateDirectory(Path.Combine(sums, "packages", p.Target.Replace(' ', '/'))).FullName;
            File.WriteAllBytes(Path.Combine(path, "files.sum"), packed.Files);
            File.WriteAllBytes(Path.Combine(path, "dependencies.sum"), packed.Dependencies);
            File.WriteAllBytes(Path.Combine(feed, Package.FileName(p.Target)), packed.Archive);
            rows.Add(new(p, packed.Archive.Length, packed.Files.Length, packed.Dependencies.Length,
                         packed.CompressedFiles, packed.CompressedDependencies,
                         packed.RelUpdated, ranges));
        }
        File.WriteAllBytes(Path.Combine(sums, "packages.sum"), Checksums.List(graph.Roots.Select(t => project[t])));
        var resolution = example ? await server.ResolveExample(feed) : null;
        string status = resolution != null ? await Client.Check(temp, feed, sums, graph.Roots, resolution) : "Not requested";
        report.Add(options, rows, status, resolution);
        File.WriteAllText(Path.Combine(output, "REPORT.md"), report.ToString());
    }
}
finally
{
    Directory.Delete(temp, true);
}
