using System.Text;

record Row(Package Package, int Size, int Files, int Dependencies, int Tail, bool Updated, Slice? Slice);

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
            .AppendLine($"The {edges} distinct parent and dependency pairs took {graph.Layers.Count} rounds, starting with the leaves. The round sizes were {string.Join(", ", graph.Layers)}. No cycle or missing lower bound blocked this run. Each parent records the finished repack of each child. A different child digest changes the parent’s dependencies.sum, then files.sum, then the archive.")
            .AppendLine()
            .AppendLine("The consumer packages.sum covers only the input versions. The package directories include all lower bounds. Every row below gives byte counts. Tail counts start at the files.sum local header and include the central directory and end record.")
            .AppendLine()
            .AppendLine("## Input rules")
            .AppendLine()
            .AppendLine($"Mixed-case nuspec names occur in {roots.Count(p => p.Nuspec != p.Nuspec.ToLowerInvariant())} input packages and {mixed} in the complete graph. Percent signs occur in {roots.Count(p => p.Escapes.Length != 0)} input packages and {escaped.Count} in the complete graph, across {escaped.Sum(p => p.Escapes.Length)} paths. Keeping either violation is an intentional negative test. An explicit rename updates the manifest target when relationships are retained. Dropping OPC removes the relationship itself.")
            .AppendLine()
            .AppendLine("## Runs")
            .AppendLine()
            .AppendLine("Variant names give the OPC choice, nuspec choice and percent choice in order. Each run packs every archive twice and compares all bytes. Each suffix request must return HTTP 206 and contain the full list and ZIP directory. Library requests fetch a single stored entry including its local header. The client checks its size and both hashes against the list from the suffix. Packages without a DLL under lib have no library request.")
            .AppendLine()
            .AppendLine("| Variant | Repeated builds | Suffixes | Libraries | Relationships changed | Checksum verifier and SDK |")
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

    public void Add(Options options, List<Row> rows, string status)
    {
        Console.WriteLine(status);
        summary.AppendLine($"| [{options.Label}]({options.Label}/packages.sum) | {rows.Count} | {rows.Count} | {rows.Count(r => r.Slice != null)} | {rows.Count(r => r.Updated)} | {status} |");
        details.AppendLine($"## {options.Label}").AppendLine()
            .AppendLine("| Package | Published | Repacked | files.sum | dependencies.sum | Tail | Library range (inclusive) |")
            .AppendLine("|---|---:|---:|---:|---:|---:|---|");
        foreach (var row in rows.OrderByDescending(r => graph.Roots.Contains(r.Package.Target))
                                .ThenBy(r => r.Package.Target, StringComparer.Ordinal))
        {
            var p = row.Package;
            var path = $"{options.Label}/packages/{p.Target.Replace(' ', '/')}";
            string range = row.Slice is Slice s ? $"{s.Path} ({s.Start}–{s.Start + s.Bytes - 1})" : "None";
            details.AppendLine($"| {p.Target} | {p.Bytes.Length} | {row.Size} | [{row.Files}]({path}/files.sum) | [{row.Dependencies}]({path}/dependencies.sum) | {row.Tail} | {range} |");
        }
        details.AppendLine();
    }

    public override string ToString() => (summary.ToString() + "\n" + details).ReplaceLineEndings("\n").TrimEnd() + "\n";
}
