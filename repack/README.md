# Repack NuGet packages for local tests

This C# tool makes test archives for the [NuGet Package Integrity Proposal](https://gist.github.com/richlander/0e3a0abdbff6d03faa5c96824a4024e4). A repack has a published ID and version with **different bytes**. Never publish it, use it as a migration, or install it in your normal package cache. The [report](../repacked/REPORT.md) and checksum files are safe to inspect without creating archives.

Run from the repository root on Linux with the .NET 11 SDK, SHA3-512 support, Bash, Info-ZIP, OpenSSL, GNU core utilities, awk and sed. The project uses the SDK’s NuGet version parser and framework selection library. These commands isolate the tool build as well as the test restores. Each output directory must be empty or new.

```sh
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
export NUGET_PACKAGES="$scratch/build"
dotnet build repack

# Repack one published package and its lower bounds into a temporary feed.
dotnet run --no-build --project repack -- Newtonsoft.Json 13.0.3 "$scratch/single" \
    --opc keep --nuspec rename --percent decode --keep-archives

# Run all eight variants, including the independent verifier and SDK restores.
dotnet run --no-build --project repack -- --project csharp-example/packages.sum "$scratch/results" \
    --matrix --check-example
cat "$scratch/results/REPORT.md"
```

The checked-in report and archive digests describe one run. ZIP bytes can differ on another machine. The verifier checks each run against its own archives.

## Choices

Choose each flag explicitly or use `--matrix` for all eight combinations. Each output directory is named for the choices in the order below.

| Flag | Values | Effect |
|---|---|---|
| `--opc` | `keep`, `drop` | Preserve or remove `[Content_Types].xml`, `_rels/.rels` and the core properties `.psmdcp` file. |
| `--nuspec` | `keep`, `rename` | Preserve the spelling or lowercase the root nuspec name. With OPC retained, renaming also changes the manifest target in `_rels/.rels`. |
| `--percent` | `keep`, `decode` | Preserve literal names or percent-decode them once before writing the new archive. The escapes observed here all encode `+`. |

The tool reports the original mixed-case nuspecs and paths containing `%`. Preserving a violation tests client behavior outside the proposal. The rename and decode switches change the archive before the manifest is generated. The rule for recording paths in `files.sum` stays the same. The tool rejects unsafe paths, ASCII case collisions and ambiguous decoding. The relationship edit handles the double-quoted UTF-8 manifest targets in these inputs. It fails if it cannot verify the new target. The OPC experiment preserves the other XML, including the original content-type declarations. It does not attempt general OPC validation.

The default run retains checksum files and a Markdown report. `--keep-archives` also retains the feeds under `OUTPUT/feeds`. Use that flag only with disposable storage. The tool has no upload operation. Its range server listens on a temporary loopback port.

## Pack order

The tool downloads the exact versions from nuget.org and compares each original archive’s size and SHA-512 with its catalog record. In project mode it also checks all three input facts against the published packages. It follows every nuspec group recursively. A bare version is an inclusive minimum. An absent, floating or exclusive minimum fails this experiment. A cycle or missing download also fails because this experiment needs a complete graph.

The repacker deliberately requires complete lists to measure the cost of that constraint. It follows all nuspec groups, even those outside the restored target framework. The [packing order table](../repacked/REPORT.md#packing-order-with-complete-dependency-lists) shows how the four restored packages expanded to 98 package versions. It shows how many packages were ready in each round and traces one chain through all 17 rounds.

For example, `System.Text.Json` needs the repacked digests of `System.IO.Pipelines` and `System.Text.Encodings.Web`. Both become ready in round 16, so `System.Text.Json` waits until round 17. That depth depends on how much of the graph changes. If only the four project packages were being rebuilt and the other 94 digests were already known, complete lists would require just two rounds. The first could pack `Newtonsoft.Json`, `System.IO.Pipelines` and `System.Text.Encodings.Web` together. The second could pack `System.Text.Json`.

Under the [proposal](../README.md#file-names-and-required-facts), `pack` can omit unavailable sibling entries with a warning. That removes the need to wait for those two digests. The shell verifier checks the stricter experiment here. Its requirement that every lower bound appear applies only to these complete examples.

## Compression and checksum stability

The repacker removes `.signature.p7s` and directory entries. It sorts the ordinary entries by their UTF-8 names. It then writes the root nuspec, `dependencies.sum` and `files.sum`, in that order. It rejects any other order in the local records or the central directory. It fixes the timestamp at 1980-01-01 00:00:00 and uses [NuGet’s compression setting](https://github.com/NuGet/NuGet.Client/blob/dev/src/NuGet.Core/NuGet.Packaging/PackageCreation/Authoring/PackageBuilder.cs), `CompressionLevel.Optimal`.

The tool writes each archive once. It generates `dependencies.sum` twice from the same dependency observations and generates `files.sum` from the original files and again from the uncompressed ZIP entries. Each pair must match byte for byte, including the copy inside the archive.

The digest of `files.sum` identifies the content. Recompressing the same files can change the archive digest while leaving that list unchanged. A parent that records a different dependency digest has different inputs. Its `dependencies.sum` changes, and so does its `files.sum`.

The [size tables](../repacked/REPORT.md#runs) show each checksum file’s raw size and its compressed payload size. The difference between the published and repacked archive sizes also includes ZIP metadata, recompression, the removed signature and any dropped OPC files.

## What the checks establish

- The tool checks that the ZIP end record occupies the final 22 bytes and declares a zero-length archive comment. The first request always sends `Range: bytes=-65536`. The server returns the whole archive if it is smaller. The checker validates HTTP 206 and the response range, then reads the directory offset from the end record and the three local header offsets from the directory.
- A hit means that the first response included the whole directory and all three final entries with their local headers. The [Tail column](../repacked/REPORT.md#runs) measures the bytes from the nuspec local header through the end of the archive. For a miss the checker requests only the missing prefix, starting with the directory if needed.
- The checker decompresses the three entries and verifies the size, SHA-512 and SHA3-512 of the nuspec and `dependencies.sum` using the returned `files.sum`. The range test separately checks both digests of the list against the packer’s observations.
- When a package has a DLL under `lib/`, the checker validates the first such entry. It reuses bytes already in the response and requests only the remaining bytes. It decompresses the library and verifies its size and both digests against the downloaded list.
- `--check-example` is for the example project graph. It runs [verify.sh](../csharp-example/verify.sh) in repack mode. The verifier reads both lists from the ZIP, compares them with the saved copies and independently rebuilds the checksums. Its nuspec parser covers the single-line bare versions in this graph. The catalog checks apply to the published originals only.
- An isolated prerequisite restore obtains any missing .NET 8 targeting and host packs. The test restore has only the local feed and a fresh packages folder. The tool compares the restored graph, cached archives and root checksum files with the repack. It removes the scratch folders afterward. Successful extraction by today’s SDK says nothing about future checksum enforcement.

### Suffix-only project resolution

With `--check-example`, a separate [resolver](SuffixGraph.cs) starts from the literal references and target framework in `Example.csproj`. It discovers transitive dependencies from the returned nuspecs. It reads neither the packing graph nor `packages.sum`. The loopback endpoint accepts one type of request, `Range: bytes=-65536`, and refuses archives small enough to arrive in full. Each response must contain all three entries and the directory. A missing byte fails this test. The [report](../repacked/REPORT.md#suffix-only-project-resolution) counts the response bodies and sums the archive lengths given in `Content-Range`.

The resolver reads each verified nuspec, uses NuGet’s framework reducer to select the nearest dependency group and follows inclusive lower bounds. This example has one version per package ID. The resolver rejects conflicting versions and does no MSBuild evaluation or version negotiation. Checking against a list from the same response establishes internal consistency. An independent trusted digest is needed to authenticate that list. The tool compares the resulting package versions and edges with a separate SDK restore.

Run `dotnet run --project repack/tests` to check the 65,536-byte boundary, incomplete suffixes, invalid entry orders, changes to either listed metadata file and ZIP archive comments. The resolver tests reject a full response and a suffix missing one byte of the nuspec header. These tests use in-memory ZIP fixtures, a loopback HTTP server and simulated HTTP responses.

## Measuring archive variation

The [comparison table](../repacked/REPORT.md#archive-variation-across-runtimes) uses a separate experiment. The [measurement program](measure/Program.cs) runs the same repacker on the same four published packages in each environment. It uses the `keep-rename-decode` choices and holds each package’s dependency observations fixed at the checked-in values. Repacking the entire graph independently on each machine would let a changed child archive digest change the parent’s content.

The test runs one portable .NET 8 assembly with each runtime. For .NET 8.0.28, 9.0.14, 10.0.8 and 11.0.0, it compares macOS 27.3.1 Arm64 with Ubuntu 26.04 Arm64 to vary the OS, and Ubuntu 26.04 Arm64 with Ubuntu 26.04 x64 to vary the architecture. Linux Arm64 runs under QEMU user-mode emulation on the Linux x64 host. The comparison also includes the other installed macOS runtimes and Linux container environments, including Alpine and Azure Linux. Windows and native Linux Arm64 were unavailable.

The [raw measurements](measure/results.tsv) have one row per package, OS, process architecture and runtime version. Repeated runs of the same combination with identical results appear once. The last three columns are SHA-512 digests of the archive, the uncompressed `files.sum` and the compressed payloads. The payload digest covers each entry’s four-byte little-endian compressed length followed by its compressed bytes in directory order. It excludes ZIP headers. The program checks both embedded lists against the fixed inputs and keeps the repacks in memory.

To repeat a measurement, run these commands from the repository root. Use the same input archives and compiled measurement application across machines. Set `runtime` to an exact installed runtime version and `environment` to a label describing the host. Older macOS runtimes need an `openssl` on PATH with SHA3-512 support.

```sh
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
export NUGET_PACKAGES="$scratch/cache"
dotnet publish repack/measure -c Release -o "$scratch/app"
mkdir "$scratch/inputs"
awk '$3 ~ /^size:/ {print $1, $2}' csharp-example/packages.sum |
while read -r id version; do
    name="$id.$version.nupkg"
    curl -fsSL "https://api.nuget.org/v3-flatcontainer/$id/$version/$name" -o "$scratch/inputs/$name"
done
runtime=11.0.0
environment=ubuntu26.04
dotnet exec --fx-version "$runtime" "$scratch/app/Measure.dll" "$scratch/inputs" "$environment" | tee "$scratch/rows.tsv"
```

The measurement program validates the published inputs against `csharp-example/packages.sum`. The main report generator reads the saved measurements when rendering the four-package example. It does not rerun the cross-machine comparison.
