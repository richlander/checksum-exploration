using System.Text;

record Row(Package Package, int Size, int Files, int Dependencies,
           long CompressedFiles, long CompressedDependencies, bool Updated, RangeResult Ranges);

class Report
{
    readonly StringBuilder summary = new();
    readonly StringBuilder resolutions = new();
    readonly StringBuilder details = new();
    readonly Graph graph;
    readonly List<(string Variant, Row Row)> measurements = new();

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
            .AppendLine("All sizes are in bytes. Published and repacked sizes cover the entire archive. Each checksum column gives the uncompressed file size followed by its compressed ZIP payload size, excluding headers. The total size change also reflects signature removal, optional packaging files and recompression. The Tail column measures the bytes from the local header for the nuspec through the end of the archive, including the central directory and end record. The client derives this number after the request.")
            .AppendLine()
            .Append(ArchiveComparison())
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
            .AppendLine("Variant names give the OPC choice, nuspec choice and percent choice in order. The first request always sends `Range: bytes=-65536`. A hit means the HTTP 206 response contained the entire central directory and the final three entries with their local headers, in order. The checker uses those bytes alone to verify the size, SHA-512 and SHA3-512 of the nuspec and `dependencies.sum` against `files.sum`. Smaller packages arrive in full. The checker reads the final 22 bytes as the ZIP end record, rejects archive comments and verifies both file list digests. It reuses downloaded bytes when checking a library.")
            .AppendLine()
            .AppendLine("| Variant | Matching checksum pairs | 64 KiB hits | Largest tail (bytes) | Libraries | Relationships changed | Checksum verifier and SDK |")
            .AppendLine("|---|---:|---:|---:|---:|---:|---|");
        if (escaped.Count > 0)
        {
            details.AppendLine("## Original paths containing percent signs").AppendLine();
            foreach (var p in escaped.OrderBy(p => p.Target, StringComparer.Ordinal))
                foreach (string path in p.Escapes)
                    details.AppendLine($"- `{p.Target}/{path}`");
            details.AppendLine();
        }
    }

    string ArchiveComparison()
    {
        // Retain the separate cross-machine experiment when refreshing this graph.
        using var reader = new StreamReader(typeof(Report).Assembly.GetManifestResourceStream("comparison.tsv")!);
        var groups = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Skip(1).Select(line => line.TrimEnd('\r').Split('\t')).GroupBy(row => row[3])
            .OrderBy(group => group.Key, StringComparer.Ordinal).ToList();
        if (!graph.Roots.SequenceEqual(groups.Select(g => g.Key))) return "";

        int count = groups.First().Count();
        var section = new StringBuilder()
            .AppendLine("## Archive variation across runtimes")
            .AppendLine()
            .AppendLine($"Each package was repacked in [**{count} environments**](../repack/measure/results.tsv) with the same published input and the same `dependencies.sum` from `keep-rename-decode`. The table gives archive sizes in bytes. Matches use the full SHA-512 digest of each `files.sum` against the checked-in list.")
            .AppendLine()
            .AppendLine("| Package | .NET 8 | .NET 9 | .NET 10 and 11 | Distinct archive digests | `files.sum` matches |")
            .AppendLine("|---|---:|---:|---:|---:|---:|");
        foreach (var group in groups)
        {
            string Size(params string[] versions) => group.Where(row => versions.Contains(row[2].Split('.')[0]))
                .Select(row => row[4]).Distinct().Single();
            int archives = group.Select(row => row[5]).Distinct().Count();
            if (group.Count() != count || group.Select(row => row[6]).Distinct().Count() != 1)
                throw new InvalidDataException($"Inconsistent measurements for {group.Key}");
            section.AppendLine($"| {group.Key} | {Size("8")} | {Size("9")} | {Size("10", "11")} | {archives} | {count}/{count} |");
        }
        return section.AppendLine()
            .AppendLine("Only the .NET version changed the compressed payloads and archive digests in these tests. .NET 8 and 9 each produced a different archive. All tested .NET 10 and 11 builds agreed. At matching runtime versions the digests agreed across macOS Arm64, Linux Arm64 under QEMU and Linux x64. See the [measurement method](../repack/README.md#measuring-archive-variation).")
            .AppendLine().ToString();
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

    public void Add(Options options, List<Row> rows, string status, SuffixGraph? resolution)
    {
        Console.WriteLine(status);
        if (resolution != null)
        {
            if (resolutions.Length == 0)
            {
                resolutions.AppendLine("## Suffix-only project resolution").AppendLine()
                    .AppendLine($"The resolver starts from the two references in [Example.csproj](../csharp-example/Example.csproj). It selects the nearest dependency group for `{resolution.Framework}` in each verified nuspec and follows inclusive lower bounds. It reads no lock file or package index. The server accepts only `Range: bytes=-65536` and refuses to return a whole archive. Each package takes one HTTP 206 response. The table counts response bodies and uses the full sizes from `Content-Range`.")
                    .AppendLine()
                    .AppendLine("The resolver checks consistency with the returned `files.sum`. Authenticating that list would require a trusted digest. The separate SDK restore checks package versions and dependency edges after resolution. Its traffic is excluded.")
                    .AppendLine();
                foreach (var (parent, children) in resolution.Edges)
                    resolutions.AppendLine($"- `{parent}` depends on " + (children.Length == 0 ? "no other packages" : string.Join(", ", children.Select(c => $"`{c}`"))) + ".");
                resolutions.AppendLine().AppendLine("| Variant | Requests | Bytes fetched | Archive bytes | Fetched |")
                    .AppendLine("|---|---:|---:|---:|---:|");
            }
            resolutions.AppendLine(FormattableString.Invariant($"| {options.Label} | {resolution.Edges.Count} | {resolution.Fetched} | {resolution.Total} | {100.0 * resolution.Fetched / resolution.Total:F2}% |"));
        }
        measurements.AddRange(rows.Select(row => (options.Label, row)));
        summary.AppendLine($"| [{options.Label}]({options.Label}/packages.sum) | {rows.Count} | {rows.Count(r => r.Ranges.Fits)}/{rows.Count} | {rows.Max(r => r.Ranges.Tail)} | {rows.Count(r => r.Ranges.Library != null)} | {rows.Count(r => r.Updated)} | {status} |");
        details.AppendLine($"## {options.Label}").AppendLine()
            .AppendLine("| Package | Published | Repacked | files.sum (raw / ZIP) | dependencies.sum (raw / ZIP) | Tail | Library range (inclusive) |")
            .AppendLine("|---|---:|---:|---:|---:|---:|---|");
        foreach (var row in rows.OrderByDescending(r => graph.Roots.Contains(r.Package.Target))
                                .ThenBy(r => r.Package.Target, StringComparer.Ordinal))
        {
            var p = row.Package;
            var path = $"{options.Label}/packages/{p.Target.Replace(' ', '/')}";
            string range = row.Ranges.Library is Slice s ? $"{s.Path} ({s.Start}–{s.Start + s.Bytes - 1})" : "None";
            details.AppendLine($"| {p.Target} | {p.Bytes.Length} | {row.Size} | [{row.Files}]({path}/files.sum) / {row.CompressedFiles} | [{row.Dependencies}]({path}/dependencies.sum) / {row.CompressedDependencies} | {row.Ranges.Tail} | {range} |");
        }
        details.AppendLine();
    }

    public override string ToString()
    {
        var groups = measurements.GroupBy(m => m.Row.Package.Target);
        int hits = groups.Count(group => group.All(m => m.Row.Ranges.Fits));
        var largest = measurements.MaxBy(m => m.Row.Ranges.Tail);
        string result = $"The first 64 KiB request covered the nuspec, `dependencies.sum`, `files.sum` and the central directory for **{hits} of {graph.Order.Count} packages** " +
            $"in every tested variant. The largest tail was **{largest.Row.Ranges.Tail} bytes** " +
            $"for `{largest.Row.Package.Target}` in `{largest.Variant}`.";
        return (summary.ToString() + "\n" + result + "\n\n" + (resolutions.Length == 0 ? "" : resolutions.ToString() + "\n") + details).ReplaceLineEndings("\n").TrimEnd() + "\n";
    }
}
