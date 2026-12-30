using System.Text;

record Row(Package Package, int Size, int Files, int Dependencies,
           long CompressedFiles, long CompressedDependencies, int Tail, bool Updated, Slice? Slice);

class Report
{
    readonly StringBuilder summary = new();
    readonly StringBuilder details = new();
    readonly Graph graph;

    public Report(Graph graph)
    {
        this.graph = graph;
        var escaped = graph.Order.Where(p => p.Escapes.Length != 0).ToList();
        var mixed = graph.Order.Count(p => p.Nuspec != p.Nuspec.ToLowerInvariant());
        var edges = graph.Order.Sum(p => p.Dependencies.Length);
        var roots = graph.Order.Where(p => graph.Roots.Contains(p.Target)).ToList();
        summary.AppendLine("# Local checksum-style repacks")
            .AppendLine()
            .AppendLine("These are private test builds. The IDs and versions belong to published packages with different bytes. Never publish these archives. The original packages remain unchanged.")
            .AppendLine()
            .AppendLine($"This run used .NET {Environment.Version}. The input has {roots.Count} package versions. Following every nuspec group at its inclusive lower bound adds {graph.Order.Count - roots.Count} more. All {graph.Order.Count} published sizes and SHA-512 digests matched the NuGet catalog. The repacks have no catalog or transparency log records.")
            .AppendLine()
            .AppendLine("The consumer’s `packages.sum` covers the input versions. The package directories include all lower bounds. The digest of `files.sum` identifies the package content. The archive digests in the checked-in files come from one run. Another machine can produce different ZIP bytes and archive digests. This is expected.")
            .AppendLine()
            .AppendLine("The tool writes each archive once with `CompressionLevel.Optimal`, fixed entry order and fixed timestamps. It generates both checksum files twice and checks that their bytes agree for the same inputs. If a dependency archive changes, its size or digest can change the parent’s `dependencies.sum` and therefore its `files.sum`.")
            .AppendLine()
            .AppendLine("All sizes are in bytes. Published and repacked sizes cover the entire archive. Each checksum column gives the uncompressed file size followed by its compressed ZIP payload size, excluding headers. The total size change also reflects signature removal, optional packaging files and recompression. The tail starts at the local header for `files.sum` and includes the central directory and end record.")
            .AppendLine()
            .AppendLine("## Packing order with complete dependency lists")
            .AppendLine()
            .AppendLine($"The experiment changed every archive. Recording all {edges} dependency relationships in `dependencies.sum` required {graph.Layers.Count} successive rounds. A parent needs the final bytes of each dependency before it can write its own list. That list changes the parent’s `files.sum` and archive digest in turn.")
            .AppendLine()
            .AppendLine("A round groups packages that could be packed in parallel. The first round contains packages with no dependencies. Each later package becomes ready one round after its last dependency. These rounds measure dependency depth. They do not measure elapsed time or repeated attempts.")
            .AppendLine()
            .AppendLine("The [sibling package rule](https://gist.github.com/richlander/0e3a0abdbff6d03faa5c96824a4024e4#sibling-packages) avoids imposing this order on a release. Published digests are already available. When a sibling’s digest is unavailable, `pack` leaves out that entry and warns. The file itself is still required.")
            .AppendLine()
            .AppendLine("Each package in the chain below depends on the one in the preceding row. The last column shows when the original input packages become ready.")
            .AppendLine()
            .AppendLine("| Round | Packages ready | One longest chain | Input packages ready |")
            .AppendLine("|---:|---:|---|---|");
        AppendPackingOrder();
        summary.AppendLine()
            .AppendLine("## Input rules")
            .AppendLine()
            .AppendLine($"Mixed-case nuspec names occur in {roots.Count(p => p.Nuspec != p.Nuspec.ToLowerInvariant())} input packages and {mixed} in the complete graph. Percent signs occur in {roots.Count(p => p.Escapes.Length != 0)} input packages and {escaped.Count} in the complete graph, across {escaped.Sum(p => p.Escapes.Length)} paths. Keeping either violation is an intentional negative test. An explicit rename updates the manifest target when relationships are retained. Dropping OPC removes the relationship itself.")
            .AppendLine()
            .AppendLine("## Runs")
            .AppendLine()
            .AppendLine("Variant names give the OPC choice, nuspec choice and percent choice in order. Each suffix request must return HTTP 206 and contain the full list and ZIP directory. Library requests fetch one entry including its local header. The client decompresses the list and the library before checking the library’s size and both hashes. Packages without a DLL under lib have no library request.")
            .AppendLine()
            .AppendLine("| Variant | Matching checksum pairs | Suffixes | Libraries | Relationships changed | Checksum verifier and SDK |")
            .AppendLine("|---|---:|---:|---:|---:|---|");
        if (escaped.Count > 0)
        {
            details.AppendLine("## Original paths containing percent signs").AppendLine();
            foreach (var p in escaped.OrderBy(p => p.Target, StringComparer.Ordinal))
                foreach (string path in p.Escapes)
                    details.AppendLine($"- `{p.Target}/{path}`");
            details.AppendLine();
        }
    }

    void AppendPackingOrder()
    {
        var rounds = new Dictionary<string, int>();
        foreach (var package in graph.Order)
            rounds[package.Target] = 1 + package.Dependencies.Select(t => rounds[t]).DefaultIfEmpty().Max();

        // Follow a deepest dependency backwards. Pick the first target in byte order on ties.
        var packages = graph.Order.ToDictionary(p => p.Target);
        var chain = new string[graph.Layers.Count];
        chain[^1] = graph.Order.First(p => rounds[p.Target] == chain.Length).Target;
        for (int i = chain.Length - 1; i > 0; i--)
            chain[i - 1] = packages[chain[i]].Dependencies.First(t => rounds[t] == i);

        for (int i = 0; i < chain.Length; i++)
        {
            var inputs = graph.Roots.Where(t => rounds[t] == i + 1);
            summary.AppendLine($"| {i + 1} | {graph.Layers[i]} | {chain[i]} | {string.Join(", ", inputs)} |");
        }
    }

    public void Add(Options options, List<Row> rows, string status)
    {
        Console.WriteLine(status);
        summary.AppendLine($"| [{options.Label}]({options.Label}/packages.sum) | {rows.Count} | {rows.Count} | {rows.Count(r => r.Slice != null)} | {rows.Count(r => r.Updated)} | {status} |");
        details.AppendLine($"## {options.Label}").AppendLine()
            .AppendLine("| Package | Published | Repacked | files.sum (raw / ZIP) | dependencies.sum (raw / ZIP) | Tail | Library range (inclusive) |")
            .AppendLine("|---|---:|---:|---:|---:|---:|---|");
        foreach (var row in rows.OrderByDescending(r => graph.Roots.Contains(r.Package.Target))
                                .ThenBy(r => r.Package.Target, StringComparer.Ordinal))
        {
            var p = row.Package;
            var path = $"{options.Label}/packages/{p.Target.Replace(' ', '/')}";
            string range = row.Slice is Slice s ? $"{s.Path} ({s.Start}–{s.Start + s.Bytes - 1})" : "None";
            details.AppendLine($"| {p.Target} | {p.Bytes.Length} | {row.Size} | [{row.Files}]({path}/files.sum) / {row.CompressedFiles} | [{row.Dependencies}]({path}/dependencies.sum) / {row.CompressedDependencies} | {row.Tail} | {range} |");
        }
        details.AppendLine();
    }

    public override string ToString() => (summary.ToString() + "\n" + details).ReplaceLineEndings("\n").TrimEnd() + "\n";
}
