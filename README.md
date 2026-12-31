# Dependency checksum examples

The [NuGet Package Integrity Proposal](https://gist.github.com/richlander/0e3a0abdbff6d03faa5c96824a4024e4) explains the design. This repository defines the byte format and gives complete examples. The [C# repacker](repack/README.md) builds local test packages. Its [report](repacked/REPORT.md) compares eight sets of choices for the same inputs.

| Project | Manifest | Checksums |
|---|---|---|
| Go | [go.mod](go-example/go.mod) | [go.sum](go-example/go.sum) |
| Rust | [Cargo.toml](rust-example/Cargo.toml) | [Cargo.lock](rust-example/Cargo.lock) |
| Python | [six 1.17.0 wheel](https://pypi.org/project/six/1.17.0/) | [RECORD](python-example/six-1.17.0.dist-info/RECORD) |
| C# | [Example.csproj](csharp-example/Example.csproj) | [Complete NuGet examples and verification](csharp-example/checksum-examples.md) |

## NuGet checksum format

This format follows [Go’s `go.sum`](https://go.dev/ref/mod#go-sum-files) by putting the target first so readers can scan package names and versions.

`files.sum` is the primary integrity system, matching Go. It lists every file in a package with its size and digests, and the digest of that list identifies the content of the package. Go’s `h1` hash is also a digest of a list of per-file digests. `files.sum` works with and without the package archive. A client can check a complete archive, part of an archive, an extracted package or a single deployed file against it.

The package size and digest are an envelope check for the archive, in transit and at rest. They cover the published `.nupkg` byte for byte, so a client can reject a bad download with one hash before it opens the archive. They only apply to that exact archive. Go records no digest of its module zip.

A [Python wheel](https://packaging.python.org/en/latest/specifications/binary-distribution-format/) has a similar file list called `RECORD`. It records paths, hashes and sizes, leaving its own hash and size empty. The wheel format provides no external digest of the list itself. The [six example](#python-wheel-record) shows the distinction between checking the archive and checking that list.

Two terms from the proposal describe packages.

- An **embedded-signature-style** package uses the NuGet package format as of 2026. Its signatures are written into the archive, and it contains no checksum files.
- A **checksum-style** package carries `dependencies.sum` and `files.sum` and has no embedded signature. The registry never modifies the archive.

### Header and text

Line 1 is exactly `# nuget-checksum/v1`. The leading `#` sorts before every package ID and lets readers skip the header with the usual comment rule.

The version suffix `/v1` replaces `-v1`. It follows the convention used by [age](https://age-encryption.org/v1), [in-toto](https://github.com/in-toto/attestation/blob/main/spec/v1/statement.md), [SLSA](https://slsa.dev/spec/v1.1/provenance) and [Sigsum](https://git.glasklar.is/sigsum/project/documentation/-/blob/log.md-release-v1.0.0/log.md). The slash separates the version cleanly from a hyphenated name. Both `:` and `@` already have other meanings in these formats.

`packages.sum`, `dependencies.sum` and `files.sum` use a constant header so independent changes are easy to merge. Package and file targets can have different numbers of space-separated fields, and paths can contain spaces. A single field count cannot describe every line. The header carries no counts, dates or other data. Writers can merge or concatenate records, keep one unchanged header and apply the [line order](#line-order) and the [reader and writer rules](#readers-and-writers).

Write UTF-8 without a byte order mark. End every line with LF, including the last. Write no blank lines or comments after the header.

### Lines and targets

Each line after the header has the form `<target> <key>:<value>`. A package target is `<id> <version>`. A file target is `<id> <version>/<path>`. Lowercase the ID. Normalize the version using NuGet rules and lowercase it.

Split the line at its last space to separate the target from the fact. This preserves spaces in paths. Split the target at its first space to get the ID. The version runs from there to the first `/` or the end. Everything after that slash is the path.

### Keys and bytes

The two digest keys below use 128 lowercase hexadecimal characters each. For a file target, hash the uncompressed content of the file. A reference to `files.sum` covers that complete file, including its header and final LF.

- `size` is the number of bytes covered by the digests for that target. Write a decimal integer from `0` through `9223372036854775807`, with no sign or leading zeros.
- `sha512` means SHA-512. It replaces `sha2-512` to follow common tools such as `openssl dgst -sha512`, the [OCI digest identifier](https://github.com/opencontainers/image-spec/blob/main/descriptor.md) and the [NuGet catalog’s `SHA512` name](https://learn.microsoft.com/en-us/nuget/api/catalog-resource).
- `sha3-512` means SHA3-512. [IANA](https://www.iana.org/assignments/named-information/named-information.xhtml) uses this spelling, and [PHP](https://www.php.net/manual/en/function.hash-algos.php) lists both digest keys.

### File names and required facts

The fixed lowercase names are `packages.sum`, `dependencies.sum` and `files.sum`. A consumer keeps `packages.sum`. A checksum-style package carries `dependencies.sum` and `files.sum` at its root. The two package lists have different names because they have different [reader and writer rules](#readers-and-writers). The following facts are required. File targets in `packages.sum` and `dependencies.sum` carry only digests.

**Consumer packages.** Restore writes each version it used, including transitive dependencies, to `packages.sum`. Every entry requires three lines. They give the package `size`, the package `sha512` and the `sha512` of `<id> <version>/files.sum`. An archive digest alone cannot verify extracted files.

**Placement.** The checksum file sits beside the file that specifies the version. That is the project file by default. Central package management places it beside `Directory.Packages.props`. A `VersionOverride` puts that version back beside the project. Restore records the version it actually saw where that version was specified. A central version that is always overridden gets no entry. The SDK supplies checksums for versions it specifies implicitly.

For a full download, restore hashes the embedded `files.sum` or computes the list from the published archive. For a partial download it can take the digest from the log. On a logged feed, restore checks new entries against the log record and then uses the recorded values on subsequent restores. Extra entries may stay in the file.

**Package dependencies.** Every checksum-style package must contain `dependencies.sum` at its root. The file records the dependencies whose digests were available at pack time. A missing dependency entry is allowed. Each entry that appears must be complete.

- Consider only direct dependencies from the union of all nuspec groups. Every dependency needs an inclusive lower bound. Use that version, deduplicate by ID and version, and omit target frameworks.
- `pack` looks for the digests in `packages.sum` or the log. If it cannot find them, it omits the whole entry and warns. The package remains valid. If no entries remain, write only the header.
- For each recorded dependency, write `size`, `sha512` and `sha3-512` for the package and both digests for its `files.sum`.
- Restore checks each restored package against the entries for that version in its dependents’ `dependencies.sum` files. A mismatch is an error. If two dependents disagree about the same package version, restore fails even when it selected another version. Where no observation exists, `packages.sum` and the log cover the version.

A sibling built in the same release may have no published digest yet. Requiring that digest would force the sibling to finish packing first. The [repacking experiment](repacked/REPORT.md#packing-order-with-complete-dependency-lists) illustrates the cost. Replacing all 98 archives and recording all 569 dependency relationships produced a chain of **17 packing rounds**. Published dependencies with known digests add no such wait. The proposal allows [sibling omissions](https://gist.github.com/richlander/0e3a0abdbff6d03faa5c96824a4024e4#sibling-packages) and describes how [staging](https://gist.github.com/richlander/0e3a0abdbff6d03faa5c96824a4024e4#releases) can cover a release after the build.

The [published examples](csharp-example/checksum-examples.md#3-direct-references) use the lower bounds available today. A shared source commit cannot establish which digests were available at pack time.

**Package contents.** In `files.sum`, write `size`, `sha512` and `sha3-512` for every file except the root `files.sum` itself. That includes `dependencies.sum`. Omit directory entries.

### Paths and lookup

Copy each archive entry name exactly into `files.sum`. Preserve case and separators. Do not normalize names or decode percent escapes. Copying names as seen is deterministic and preserves the spelling needed on case-sensitive file systems. An archive can list the same name more than once. When every entry with that name has identical bytes, they are one file and `files.sum` lists it once. When their bytes differ, the archive has no `files.sum`. Ten `microsoft.extensions.*` 3.1.0 packages on nuget.org list `packageIcon.png` twice with identical bytes.

For comparison during lookup, treat ASCII `A` through `Z` as equal to `a` through `z`. Leave all other characters unchanged. Two distinct paths that compare equal under this rule make the entire `files.sum` invalid. A package that depends on case alone to distinguish files is suspect because some operating systems treat those files as one.

Readers use this same comparison for stored paths. It gives at most one match and finds a nuspec that today’s client saved in lowercase. Lookup therefore needs no nuspec exception. Use the original spelling for serialization and ordering. The [lowercase requirement for publication](#open-questions) remains unresolved.

Checksum-style publication also requires portable names. The proposal rejects names containing `%` because current clients decode percent escapes on extraction. That restriction does not change how a detached list records an existing archive.

### Two forms of files.sum

**In-package.** The final three entries of a checksum-style archive are the root nuspec, `dependencies.sum` and `files.sum`, in that order. The local file records and the central directory must agree on this order. The packer computes `files.sum` from the original files and `dependencies.sum`. On upload, the registry requires an exact match between the listed paths and the archive’s file entries except for `files.sum` itself. This list records what the publisher expected and the registry observed.

A checksum-style archive has no ZIP archive comment. Its end-of-central-directory record occupies the final 22 bytes. A client requests the last 64 KiB with `Range: bytes=-65536`, reads the end record and central directory, then locates all three entries by their local header offsets. If any part is missing, the client requests the missing bytes. With these entries together, the client can check the nuspec and `dependencies.sum` against `files.sum` and follow the dependencies for its target framework without fetching library data separately. The client needs no recorded tail length. The [repack report](repacked/REPORT.md#runs) measures how often one request suffices.

**Detached.** For an embedded-signature-style package, the list records only what was observed. It includes packaging files such as `.signature.p7s`, `[Content_Types].xml`, `_rels/.rels` and `.psmdcp` files. Anyone with the complete archive can recompute the same bytes using the same rules.

The registry computes the list for every package of either style and records its digests in the [log](#log-record). The registry does not serve a separate copy. A client that needs the list of an embedded-signature-style package computes it from the complete archive and checks it against the log.

### Log record

The format uses these fields from each package version’s transparency log record.

- Package ID and version.
- Package size.
- Package digest, as SHA2-512 and SHA3-512.
- `files.sum` digest, as SHA2-512 and SHA3-512.

### Completeness on disk

A listed file may be absent on disk. Partial downloads deliberately leave files out. A client uses a file as package content only if its path is listed and the size and required digests match. An unlisted file cannot supply package content. The client checks the list itself against its recorded digest.

`pack` and upload check both algorithms. The proposal allows a consumer to check SHA2-512 alone. The [worked example](#global-packages-folder) checks both and distinguishes absent paths from case differences and mismatched bytes.

### Cache layout

In the proposed cache, `newtonsoft.json/13.0.3` holds only content from the package. For a checksum-style package that includes both checksum files. Registry metadata goes in `newtonsoft.json/metadata/13.0.3`. It includes the log record and proof, and the generated `files.sum` for an embedded-signature-style package. The client validates cached log records before using them.

The cache retains the published archive for use as a mirror. Today’s client puts the archive, `.nupkg.metadata` and `.nupkg.sha512` in the package directory and lowercases the nuspec name. The [global packages folder](#global-packages-folder) shows that existing behavior.

### Line order

Keep all lines for each package version together. Byte order compares UTF-8 bytes from the start. The first differing byte decides the order. If one string is a prefix of another, the shorter one comes first.

1. Compare IDs in byte order.
2. Compare versions as strings in byte order. This places `10.0.0` before `9.0.0`.
3. Place the package’s own lines before its file targets.
4. Compare paths in byte order.
5. Group each target’s lines together. Put `size` first wherever it occurs, then order all other keys by their bytes. This places `sha3-512` before `sha512`.

Machines are the main readers. Comparing bytes keeps the rule simple enough to implement in any language without a reference implementation. For people scanning the file, a short `size` line among long digests marks the start of each item.

### Readers and writers

A writer of any of the three files writes the lines in the order above, with one line per target and key.

A reader of the consumer’s `packages.sum` accepts the lines in any order and accepts identical duplicate lines. This is what makes “take both” merges work. When two branches add lines to the file, keeping both sides of the conflict gives a file that restore can read, and the next write sorts it and drops the repeats. Two different values for the same target and key make the file invalid.

A reader checks the [required facts](#file-names-and-required-facts) for each entry. A reader of `dependencies.sum` or `files.sum` requires sorted lines with no duplicates. The bytes are hashed, so there must be one canonical form. The [ordering test case](#ordering-test-case) shows the difference.

## Checksum commons

The [checksum commons](https://github.com/richlander/nuget-checksum-commons) uses the same line shape. The first line of each file is its contract name and nothing else; a day file starts with `# nuget-commons-day/v1`. Each package version has five lines, which are its `packages.sum` lines with the package ID replaced by `sha512:` and the SHA-512 of the lower-case ID:

```text
sha512:<name digest> <version> size:<n>
sha512:<name digest> <version> sha3-512:<d>
sha512:<name digest> <version> sha512:<d>
sha512:<name digest> <version>/files.sum sha3-512:<d>
sha512:<name digest> <version>/files.sum sha512:<d>
```

The name digest is the SHA-512 of the UTF-8 ID without a trailing newline. The lines are ordered by name digest, then by version bytes, then in the fixed order above. The [commons format](https://github.com/richlander/nuget-checksum-commons/blob/c999b1720a378765f064dfd4beb86e3911f6ed1236ac0d801ed6f02e66a3b819/FORMAT.md) gives the full rules, and the [sample day file](#commons-day-file) shows the project graph in this form.

## Open questions

- How should a reader interpret an archive entry name that lacks the UTF-8 flag?
- Once a package ID has a checksum-style version, must every later version be checksum-style?
- Does any published package already contain `packages.sum`, `dependencies.sum` or `files.sum` at its root?
- Should checksum-style publication require a lowercase nuspec name as the proposal says, or should ASCII case-insensitive lookup suffice without a nuspec rule?
- Should checksum-style packages keep the Open Packaging Conventions files? If a nuspec is renamed, how should the manifest relationship change?
- Should repacking reject percent escapes or translate them before writing a portable archive? The proposal rules out keeping them in a checksum-style package.
- How can older clients share the proposed cache while relying on the three files they store in the package directory today?
- How should `pack` obtain SHA3-512 if it finds only SHA2-512 in `packages.sum` and has neither the full dependency nor a log record?

## Regeneration and checks

From the repository root, run `python3 csharp-example/generate.py` on Linux to restore the project into a temporary global packages folder, download fresh archives separately from nuget.org, download one wheel from PyPI, run the [independent verifier](csharp-example/verify.sh) and refresh both Markdown files. The [verification report](csharp-example/checksum-examples.md#6-verification) lists prerequisites, commands and results. Run `python3 -m unittest discover -s csharp-example` for the offline checks.

<!-- BEGIN generated examples -->

## Ordering test case

These invented targets use real sizes and digests from unrelated inputs. The scrambled input is out of order and repeats one line. A reader accepts it as the body of a consumer’s `packages.sum`, and a writer produces the expected result from it. The same lines are invalid in `dependencies.sum` or `files.sum`, where a reader accepts only the sorted form with no duplicates. Each package has its three required lines.

### Scrambled input

```text
newtonsoft.json.bson 9.0.0 size:223531
newtonsoft.json 9.0.0 sha512:99b252bc77d1c5f5f7b51fd4ea7d5653e9961d7b3061cf9207f8643a9c7cc9965eebc84d6467f2989bb4723b1a244915cc232a78f894e8b748ca882a7c89fb92
newtonsoft.json.bson 9.0.0/files.sum sha512:dc7d5051608f13566e17426b176a8beae3749ce07dc914be6880823a5b6c7cd5fef2a8b665760d0d395cbc541197557c2daee5d2166b67125242222c4f19a4a4
newtonsoft.json 10.0.0 size:1876612
newtonsoft.json 9.0.0-preview.1 sha512:7f72944ebec565fc9e0624e610e919a2e6fd75af467cbb11fa8237aacb13f5f835cabede762823b5634f88764987c7171a193dd9113e34180d659f6aef3dcad4
newtonsoft.json 10.0.0/files.sum sha512:ac661844c55d28a694a070b68c2dc21edf654a3327b531cd4e01d51bfb9437a77a59e4893f9e8cf2d94bb1cb08502da6043dd8857a63ecaff0a661e7cbd094ee
newtonsoft.json 9.0.0/files.sum sha512:bccda38ffef65814191cfe3d0ab05a67b9f24a4d780cb4c0aa2330c009b41859a855efd44eff5f7037bec642a30bafb5ed7d18aaaea97c3a0aaef773480e922c
newtonsoft.json.bson 9.0.0 sha512:59f0fcd3a5f9b80d249b07b2669ff2774bad1c34e630fcbd7723599325c73204a6e2ed449aa3cd18f015c63dc342a086c2b4970792bda9c2e4a0d202e24924fc
newtonsoft.json 10.0.0 sha512:8c4707c5f64f3a34e14faa0f8a2ec3cb10b4d785f8fe3aefdcb3eb1d89d5cf7905f58bbd1f56a5c0fc24ffdc355d66505b2cef88c3a8b20b2ea8585f7f92d16c
newtonsoft.json 9.0.0-preview.1/files.sum sha512:42639b7c675e6bd1e7c32c93beae2953ffd7c16d17a081b540d96b3699212497f598d93a4392b85a6b36d247ab0f1a59fee812071b376b770e1a2c642801db77
newtonsoft.json 9.0.0 size:2441966
newtonsoft.json 9.0.0-preview.1 size:293375
newtonsoft.json 10.0.0 size:1876612
```

### Expected result

```text
# nuget-checksum/v1
newtonsoft.json 10.0.0 size:1876612
newtonsoft.json 10.0.0 sha512:8c4707c5f64f3a34e14faa0f8a2ec3cb10b4d785f8fe3aefdcb3eb1d89d5cf7905f58bbd1f56a5c0fc24ffdc355d66505b2cef88c3a8b20b2ea8585f7f92d16c
newtonsoft.json 10.0.0/files.sum sha512:ac661844c55d28a694a070b68c2dc21edf654a3327b531cd4e01d51bfb9437a77a59e4893f9e8cf2d94bb1cb08502da6043dd8857a63ecaff0a661e7cbd094ee
newtonsoft.json 9.0.0 size:2441966
newtonsoft.json 9.0.0 sha512:99b252bc77d1c5f5f7b51fd4ea7d5653e9961d7b3061cf9207f8643a9c7cc9965eebc84d6467f2989bb4723b1a244915cc232a78f894e8b748ca882a7c89fb92
newtonsoft.json 9.0.0/files.sum sha512:bccda38ffef65814191cfe3d0ab05a67b9f24a4d780cb4c0aa2330c009b41859a855efd44eff5f7037bec642a30bafb5ed7d18aaaea97c3a0aaef773480e922c
newtonsoft.json 9.0.0-preview.1 size:293375
newtonsoft.json 9.0.0-preview.1 sha512:7f72944ebec565fc9e0624e610e919a2e6fd75af467cbb11fa8237aacb13f5f835cabede762823b5634f88764987c7171a193dd9113e34180d659f6aef3dcad4
newtonsoft.json 9.0.0-preview.1/files.sum sha512:42639b7c675e6bd1e7c32c93beae2953ffd7c16d17a081b540d96b3699212497f598d93a4392b85a6b36d247ab0f1a59fee812071b376b770e1a2c642801db77
newtonsoft.json.bson 9.0.0 size:223531
newtonsoft.json.bson 9.0.0 sha512:59f0fcd3a5f9b80d249b07b2669ff2774bad1c34e630fcbd7723599325c73204a6e2ed449aa3cd18f015c63dc342a086c2b4970792bda9c2e4a0d202e24924fc
newtonsoft.json.bson 9.0.0/files.sum sha512:dc7d5051608f13566e17426b176a8beae3749ce07dc914be6880823a5b6c7cd5fef2a8b665760d0d395cbc541197557c2daee5d2166b67125242222c4f19a4a4
```

### Ordering file paths and keys

These invented paths reuse two real files. A strict reader rejects the scrambled input below. A writer puts the shorter path first and sorts both sets of digest keys after the size.

```text
# nuget-checksum/v1
newtonsoft.json 13.0.3/docs/A file.md sha512:c10132de14eb362d99c518a9150cf5da6b833fbdb5448e05dc6a28790d84b1204ff5a1c388f5ca50ff7a3e6b13852a4ea207772dd3ea9fabb7b42f3fc723be74
newtonsoft.json 13.0.3/docs/A file.md sha3-512:7e396aa3b581569bfa04a2f0b45a5a4dd45a21bef9ebe113001b4362c884b5fb8f19eb2182c5a582de8837164a291a5c46aeb0ac6dca8eac8648c7738963a3a2
newtonsoft.json 13.0.3/docs/A file.md size:1963
newtonsoft.json 13.0.3/docs/A file sha512:b25e04f59a2b01df173321ffc79f77f49b70032757d04ef84b6d85674fd5cd5dded584f8eb8d3d3a02b6838777d114ecd46d38551e44efb0e08647baea9af4a3
newtonsoft.json 13.0.3/docs/A file sha3-512:e83b382b64228c0b7f3311033879ff76278d2bd877fb38b083701d64aa51942f3b274c8a5a9df819977358ca8dea63009e676f823c66a26054742b3c664f1981
newtonsoft.json 13.0.3/docs/A file size:1104
```

The expected file follows.

```text
# nuget-checksum/v1
newtonsoft.json 13.0.3/docs/A file size:1104
newtonsoft.json 13.0.3/docs/A file sha3-512:e83b382b64228c0b7f3311033879ff76278d2bd877fb38b083701d64aa51942f3b274c8a5a9df819977358ca8dea63009e676f823c66a26054742b3c664f1981
newtonsoft.json 13.0.3/docs/A file sha512:b25e04f59a2b01df173321ffc79f77f49b70032757d04ef84b6d85674fd5cd5dded584f8eb8d3d3a02b6838777d114ecd46d38551e44efb0e08647baea9af4a3
newtonsoft.json 13.0.3/docs/A file.md size:1963
newtonsoft.json 13.0.3/docs/A file.md sha3-512:7e396aa3b581569bfa04a2f0b45a5a4dd45a21bef9ebe113001b4362c884b5fb8f19eb2182c5a582de8837164a291a5c46aeb0ac6dca8eac8648c7738963a3a2
newtonsoft.json 13.0.3/docs/A file.md sha512:c10132de14eb362d99c518a9150cf5da6b833fbdb5448e05dc6a28790d84b1204ff5a1c388f5ca50ff7a3e6b13852a4ea207772dd3ea9fabb7b42f3fc723be74
```

### Invalid files.sum with an ASCII case collision

This invented example gives two paths the same bytes from the Newtonsoft.Json nuspec. The paths differ only by ASCII case. A reader must reject the entire list even though the file contents match.

```text
# nuget-checksum/v1
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec size:2413
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec sha3-512:1e93be6bfb10a8e7a7395cc28f78c4dd6eece817755b590f054aae6738792b61d229261929baae424908e9ee660579cda2b8020ddc0be55c6ab71f90b7b61072
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec sha512:323d49f5fdde0c1c1939407e326ba7f802da740edf7de241cc3a87de5681d3c1354b92ebd9bf9f40f23332676b48c2810433eb36ef1d52f74e8265b6ddc35bf1
newtonsoft.json 13.0.3/newtonsoft.json.nuspec size:2413
newtonsoft.json 13.0.3/newtonsoft.json.nuspec sha3-512:1e93be6bfb10a8e7a7395cc28f78c4dd6eece817755b590f054aae6738792b61d229261929baae424908e9ee660579cda2b8020ddc0be55c6ab71f90b7b61072
newtonsoft.json 13.0.3/newtonsoft.json.nuspec sha512:323d49f5fdde0c1c1939407e326ba7f802da740edf7de241cc3a87de5681d3c1354b92ebd9bf9f40f23332676b48c2810433eb36ef1d52f74e8265b6ddc35bf1
```

### Successful lookup across a case difference

In the real list, only `Newtonsoft.Json.nuspec` appears. The lookup for the stored path `newtonsoft.json.nuspec` returns that one entry. Its size and both digests match the stored file. The archive spelling stays in the list.

## Global packages folder

These checks ran on a case-sensitive Linux file system. The lists came from the published archives. The compared files came from the global packages folder reported by `dotnet nuget locals global-packages --list`. The SDK restored into a temporary global packages folder, using today’s layout. Compare the proposed [cache layout](#cache-layout).

Run this command from the repository root to check the recorded names exactly.

```sh
cache=$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')
for package in newtonsoft.json/13.0.3 system.text.json/9.0.1; do
    list="$PWD/csharp-example/packages/$package/files.sum"
    (cd "$cache/$package" && sed -nE 's|^[^ ]+ [^/]+/(.*) sha512:([0-9a-f]+)$|\2  \1|p' "$list" | sha512sum -c)
done
```

The [verification code](csharp-example/global_packages.py) then looks up each stored path using the ASCII rule and passes the matching on-disk names to `sha512sum -c`. It also checks byte counts and SHA3-512 with OpenSSL. Each row below covers all three lines in the linked `files.sum`, counting its header as line 1.

### Newtonsoft.Json 13.0.3

Of 24 paths in [`files.sum`](csharp-example/packages/newtonsoft.json/13.0.3/files.sum), 20 passed with their recorded names, 1 passed after an ASCII case match and 3 were absent. The exact-name command reported 4 unreadable paths and exited with status 1. All 21 files found passed the size and both digest checks.

| Lines | Recorded path | Result |
|---|---|---|
| 8–10 | `Newtonsoft.Json.nuspec` | Passed as `newtonsoft.json.nuspec` |
| 14–16 | `[Content_Types].xml` | Absent |
| 17–19 | `_rels/.rels` | Absent |
| 68–70 | `package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp` | Absent |

Today’s client also keeps `.nupkg.metadata`, `newtonsoft.json.13.0.3.nupkg`, `newtonsoft.json.13.0.3.nupkg.sha512` in the package directory. They are unlisted, so a reader does not use them as package content. In the proposed cache layout, a package directory holds only content from the package.

<details>
<summary>All 20 exact-name matches that passed</summary>

| Lines | Recorded and stored path |
|---|---|
| 2–4 | `.signature.p7s` |
| 5–7 | `LICENSE.md` |
| 11–13 | `README.md` |
| 20–22 | `lib/net20/Newtonsoft.Json.dll` |
| 23–25 | `lib/net20/Newtonsoft.Json.xml` |
| 26–28 | `lib/net35/Newtonsoft.Json.dll` |
| 29–31 | `lib/net35/Newtonsoft.Json.xml` |
| 32–34 | `lib/net40/Newtonsoft.Json.dll` |
| 35–37 | `lib/net40/Newtonsoft.Json.xml` |
| 38–40 | `lib/net45/Newtonsoft.Json.dll` |
| 41–43 | `lib/net45/Newtonsoft.Json.xml` |
| 44–46 | `lib/net6.0/Newtonsoft.Json.dll` |
| 47–49 | `lib/net6.0/Newtonsoft.Json.xml` |
| 50–52 | `lib/netstandard1.0/Newtonsoft.Json.dll` |
| 53–55 | `lib/netstandard1.0/Newtonsoft.Json.xml` |
| 56–58 | `lib/netstandard1.3/Newtonsoft.Json.dll` |
| 59–61 | `lib/netstandard1.3/Newtonsoft.Json.xml` |
| 62–64 | `lib/netstandard2.0/Newtonsoft.Json.dll` |
| 65–67 | `lib/netstandard2.0/Newtonsoft.Json.xml` |
| 71–73 | `packageIcon.png` |

</details>

### System.Text.Json 9.0.1

Of 65 paths in [`files.sum`](csharp-example/packages/system.text.json/9.0.1/files.sum), 61 passed with their recorded names, 1 passed after an ASCII case match and 3 were absent. The exact-name command reported 4 unreadable paths and exited with status 1. All 62 files found passed the size and both digest checks.

| Lines | Recorded path | Result |
|---|---|---|
| 14–16 | `System.Text.Json.nuspec` | Passed as `system.text.json.nuspec` |
| 20–22 | `[Content_Types].xml` | Absent |
| 23–25 | `_rels/.rels` | Absent |
| 191–193 | `package/services/metadata/core-properties/acd6a948984d479bb74825de181933c7.psmdcp` | Absent |

Today’s client also keeps `.nupkg.metadata`, `system.text.json.9.0.1.nupkg`, `system.text.json.9.0.1.nupkg.sha512` in the package directory. They are unlisted, so a reader does not use them as package content. In the proposed cache layout, a package directory holds only content from the package.

<details>
<summary>All 61 exact-name matches that passed</summary>

| Lines | Recorded and stored path |
|---|---|
| 2–4 | `.signature.p7s` |
| 5–7 | `Icon.png` |
| 8–10 | `LICENSE.TXT` |
| 11–13 | `PACKAGE.md` |
| 17–19 | `THIRD-PARTY-NOTICES.TXT` |
| 26–28 | `analyzers/dotnet/roslyn3.11/cs/System.Text.Json.SourceGeneration.dll` |
| 29–31 | `analyzers/dotnet/roslyn3.11/cs/cs/System.Text.Json.SourceGeneration.resources.dll` |
| 32–34 | `analyzers/dotnet/roslyn3.11/cs/de/System.Text.Json.SourceGeneration.resources.dll` |
| 35–37 | `analyzers/dotnet/roslyn3.11/cs/es/System.Text.Json.SourceGeneration.resources.dll` |
| 38–40 | `analyzers/dotnet/roslyn3.11/cs/fr/System.Text.Json.SourceGeneration.resources.dll` |
| 41–43 | `analyzers/dotnet/roslyn3.11/cs/it/System.Text.Json.SourceGeneration.resources.dll` |
| 44–46 | `analyzers/dotnet/roslyn3.11/cs/ja/System.Text.Json.SourceGeneration.resources.dll` |
| 47–49 | `analyzers/dotnet/roslyn3.11/cs/ko/System.Text.Json.SourceGeneration.resources.dll` |
| 50–52 | `analyzers/dotnet/roslyn3.11/cs/pl/System.Text.Json.SourceGeneration.resources.dll` |
| 53–55 | `analyzers/dotnet/roslyn3.11/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll` |
| 56–58 | `analyzers/dotnet/roslyn3.11/cs/ru/System.Text.Json.SourceGeneration.resources.dll` |
| 59–61 | `analyzers/dotnet/roslyn3.11/cs/tr/System.Text.Json.SourceGeneration.resources.dll` |
| 62–64 | `analyzers/dotnet/roslyn3.11/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll` |
| 65–67 | `analyzers/dotnet/roslyn3.11/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll` |
| 68–70 | `analyzers/dotnet/roslyn4.0/cs/System.Text.Json.SourceGeneration.dll` |
| 71–73 | `analyzers/dotnet/roslyn4.0/cs/cs/System.Text.Json.SourceGeneration.resources.dll` |
| 74–76 | `analyzers/dotnet/roslyn4.0/cs/de/System.Text.Json.SourceGeneration.resources.dll` |
| 77–79 | `analyzers/dotnet/roslyn4.0/cs/es/System.Text.Json.SourceGeneration.resources.dll` |
| 80–82 | `analyzers/dotnet/roslyn4.0/cs/fr/System.Text.Json.SourceGeneration.resources.dll` |
| 83–85 | `analyzers/dotnet/roslyn4.0/cs/it/System.Text.Json.SourceGeneration.resources.dll` |
| 86–88 | `analyzers/dotnet/roslyn4.0/cs/ja/System.Text.Json.SourceGeneration.resources.dll` |
| 89–91 | `analyzers/dotnet/roslyn4.0/cs/ko/System.Text.Json.SourceGeneration.resources.dll` |
| 92–94 | `analyzers/dotnet/roslyn4.0/cs/pl/System.Text.Json.SourceGeneration.resources.dll` |
| 95–97 | `analyzers/dotnet/roslyn4.0/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll` |
| 98–100 | `analyzers/dotnet/roslyn4.0/cs/ru/System.Text.Json.SourceGeneration.resources.dll` |
| 101–103 | `analyzers/dotnet/roslyn4.0/cs/tr/System.Text.Json.SourceGeneration.resources.dll` |
| 104–106 | `analyzers/dotnet/roslyn4.0/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll` |
| 107–109 | `analyzers/dotnet/roslyn4.0/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll` |
| 110–112 | `analyzers/dotnet/roslyn4.4/cs/System.Text.Json.SourceGeneration.dll` |
| 113–115 | `analyzers/dotnet/roslyn4.4/cs/cs/System.Text.Json.SourceGeneration.resources.dll` |
| 116–118 | `analyzers/dotnet/roslyn4.4/cs/de/System.Text.Json.SourceGeneration.resources.dll` |
| 119–121 | `analyzers/dotnet/roslyn4.4/cs/es/System.Text.Json.SourceGeneration.resources.dll` |
| 122–124 | `analyzers/dotnet/roslyn4.4/cs/fr/System.Text.Json.SourceGeneration.resources.dll` |
| 125–127 | `analyzers/dotnet/roslyn4.4/cs/it/System.Text.Json.SourceGeneration.resources.dll` |
| 128–130 | `analyzers/dotnet/roslyn4.4/cs/ja/System.Text.Json.SourceGeneration.resources.dll` |
| 131–133 | `analyzers/dotnet/roslyn4.4/cs/ko/System.Text.Json.SourceGeneration.resources.dll` |
| 134–136 | `analyzers/dotnet/roslyn4.4/cs/pl/System.Text.Json.SourceGeneration.resources.dll` |
| 137–139 | `analyzers/dotnet/roslyn4.4/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll` |
| 140–142 | `analyzers/dotnet/roslyn4.4/cs/ru/System.Text.Json.SourceGeneration.resources.dll` |
| 143–145 | `analyzers/dotnet/roslyn4.4/cs/tr/System.Text.Json.SourceGeneration.resources.dll` |
| 146–148 | `analyzers/dotnet/roslyn4.4/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll` |
| 149–151 | `analyzers/dotnet/roslyn4.4/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll` |
| 152–154 | `buildTransitive/net461/System.Text.Json.targets` |
| 155–157 | `buildTransitive/net462/System.Text.Json.targets` |
| 158–160 | `buildTransitive/net8.0/System.Text.Json.targets` |
| 161–163 | `buildTransitive/netcoreapp2.0/System.Text.Json.targets` |
| 164–166 | `buildTransitive/netstandard2.0/System.Text.Json.targets` |
| 167–169 | `lib/net462/System.Text.Json.dll` |
| 170–172 | `lib/net462/System.Text.Json.xml` |
| 173–175 | `lib/net8.0/System.Text.Json.dll` |
| 176–178 | `lib/net8.0/System.Text.Json.xml` |
| 179–181 | `lib/net9.0/System.Text.Json.dll` |
| 182–184 | `lib/net9.0/System.Text.Json.xml` |
| 185–187 | `lib/netstandard2.0/System.Text.Json.dll` |
| 188–190 | `lib/netstandard2.0/System.Text.Json.xml` |
| 194–196 | `useSharedDesignerContext.txt` |

</details>

A failed open by `sha512sum` means it could not read the recorded path. It says nothing about a file stored under another spelling. Neither folder had a content mismatch.

## Complete examples

The [net8.0 project](csharp-example/Example.csproj) restores four packages. Newtonsoft.Json 13.0.3 and System.Text.Json 9.0.1 are embedded-signature-style packages, so their archives contain neither `dependencies.sum` nor `files.sum`. The `dependencies.sum` below is the list reconstructed from all published lower bounds. The [detached lists](csharp-example/checksum-examples.md#3-direct-references) are the `files.sum` files that the registry computes for existing packages. All of them were computed here from the published archives. No log exists yet, so there is no log record to compare them with. The [test repacks](repacked/REPORT.md) contain both lists. They have no published counterparts.

The `csharp-example/packages` folder stores these examples by package ID and version. It does not follow the [cache layout](#cache-layout).

### Project packages.sum

[`csharp-example/packages.sum`](csharp-example/packages.sum)

```text
# nuget-checksum/v1
newtonsoft.json 13.0.3 size:2441966
newtonsoft.json 13.0.3 sha512:99b252bc77d1c5f5f7b51fd4ea7d5653e9961d7b3061cf9207f8643a9c7cc9965eebc84d6467f2989bb4723b1a244915cc232a78f894e8b748ca882a7c89fb92
newtonsoft.json 13.0.3/files.sum sha512:bccda38ffef65814191cfe3d0ab05a67b9f24a4d780cb4c0aa2330c009b41859a855efd44eff5f7037bec642a30bafb5ed7d18aaaea97c3a0aaef773480e922c
system.io.pipelines 9.0.1 size:223531
system.io.pipelines 9.0.1 sha512:59f0fcd3a5f9b80d249b07b2669ff2774bad1c34e630fcbd7723599325c73204a6e2ed449aa3cd18f015c63dc342a086c2b4970792bda9c2e4a0d202e24924fc
system.io.pipelines 9.0.1/files.sum sha512:dc7d5051608f13566e17426b176a8beae3749ce07dc914be6880823a5b6c7cd5fef2a8b665760d0d395cbc541197557c2daee5d2166b67125242222c4f19a4a4
system.text.encodings.web 9.0.1 size:293375
system.text.encodings.web 9.0.1 sha512:7f72944ebec565fc9e0624e610e919a2e6fd75af467cbb11fa8237aacb13f5f835cabede762823b5634f88764987c7171a193dd9113e34180d659f6aef3dcad4
system.text.encodings.web 9.0.1/files.sum sha512:42639b7c675e6bd1e7c32c93beae2953ffd7c16d17a081b540d96b3699212497f598d93a4392b85a6b36d247ab0f1a59fee812071b376b770e1a2c642801db77
system.text.json 9.0.1 size:1876612
system.text.json 9.0.1 sha512:8c4707c5f64f3a34e14faa0f8a2ec3cb10b4d785f8fe3aefdcb3eb1d89d5cf7905f58bbd1f56a5c0fc24ffdc355d66505b2cef88c3a8b20b2ea8585f7f92d16c
system.text.json 9.0.1/files.sum sha512:ac661844c55d28a694a070b68c2dc21edf654a3327b531cd4e01d51bfb9437a77a59e4893f9e8cf2d94bb1cb08502da6043dd8857a63ecaff0a661e7cbd094ee
```

### Newtonsoft.Json 13.0.3 dependencies.sum

[`csharp-example/packages/newtonsoft.json/13.0.3/dependencies.sum`](csharp-example/packages/newtonsoft.json/13.0.3/dependencies.sum)

```text
# nuget-checksum/v1
microsoft.csharp 4.3.0 size:462324
microsoft.csharp 4.3.0 sha3-512:8f3f2204f922b1081563df0c0204822010c7cdb3ed32587b39f3b28c09a497b984155bd68aa22cf2a5050dc5fc3b63ec90a64cf968389b4c8d41a28648826a98
microsoft.csharp 4.3.0 sha512:30c440b34652c8af000557a50286b75579dd5311bf5b9da24e8e572f46a311a747cd46b7e0279607010f34e2c5ee8393041b536366c0770aea8a97c101e2d91a
microsoft.csharp 4.3.0/files.sum sha3-512:e91ffd4c64730680956dd156a4e2eefd23ffbe4b8f0bb52e00b7a25d9a9a0b9278a8812711ff0a6f2b9204bcfc3f12246b4973fa195942d14fa70244339f47a8
microsoft.csharp 4.3.0/files.sum sha512:14d12bb5ac89813143dbb53602d94e5ae7ede0bb9d64fa09d118a308d7d6f57082e799aae9feb7cbeaf7b09e1c83f2b8da88a37ab9a6aa0bb59ccecefcbc79e6
netstandard.library 1.6.1 size:17360
netstandard.library 1.6.1 sha3-512:6e8262214b4f5a3446b1e14188336efa2e325e5afef7c8dacc980cb8e2a67a43648829b7a9f50514d948c6088fe3232a79f7500e712a5dfcfb45ff673bb9f10c
netstandard.library 1.6.1 sha512:0972dc2dbb4925e896f62bce2e59d4e48639320ee38ad3016dcd485fbd6936a0ed08073ad5eef2a612dff05dfc390f3930fff9e79d87a06070eeb8128277cbd0
netstandard.library 1.6.1/files.sum sha3-512:24b5e296623eda8eba9a1673b972dcff1e6e86fe563a83cac43714701ce25321035c943d3553e8f8ddc116c5dc3affcb34d1bdd2dedabc8b32c352eb85b25e5d
netstandard.library 1.6.1/files.sum sha512:9f6b2ec86ac2d1dec44350db56c069107d9c5da8900f16ee9d0510a2c608540feb402034188b47e522856c30e1fbda09d125905703842d42a04d4d83c8e82232
system.componentmodel.typeconverter 4.3.0 size:292985
system.componentmodel.typeconverter 4.3.0 sha3-512:1b5d4e7a2947c4d8275bb6ac68bca43919dd0bcbedf0b5e588c45d41a51650aa85c007d446a91f5287e28770400c228c3ed8ca4ec01325139d5b0a8b94e2d78b
system.componentmodel.typeconverter 4.3.0 sha512:0a2b2f3c25de4a6429c6cb9fbb37409e86168921ea71ec58889912742e39e1b67f5cbe764affc3580aa0ef167c7f73a55332a0abf7b043e89185293029d8b087
system.componentmodel.typeconverter 4.3.0/files.sum sha3-512:08d3f029f71276c10ebe46abfa844b9b6f9c2d51df992c73c52b71935ef40abc49442c929591195200f6e01d6b4cdb97b0d3100fe814ef671772dd7f67bab6eb
system.componentmodel.typeconverter 4.3.0/files.sum sha512:a9ca354f44af8f76f68dd5e4c17030f2569fb4ccf73caeb688030381f8bf787b1bf6fb6e14153ec0fa2f4dc65b88efddb7cf22ba0d12742245e356f716537c7d
system.runtime.serialization.formatters 4.3.0 size:76407
system.runtime.serialization.formatters 4.3.0 sha3-512:66e72e8b45e28bd45a67797484fe50a8c47eabdffe696bcff7c7316deefbfb57d0854fa9ab854b948e4e24b915b38817aa72b72ad9814bde4ef1ab3bda64124d
system.runtime.serialization.formatters 4.3.0 sha512:5b852aca669b8826f5c71b8aaeca490b30875bde55650dc60a6ce90d81ef271554bcf636b22c14e00e6b3eef0445a44f52f41168ede3757f06afea1ee58e0908
system.runtime.serialization.formatters 4.3.0/files.sum sha3-512:86b6c10829693729bf9f07a6edbd98903728ee9c0a70699f063228444472a42afec7662a918718845bfa330a96105abd05e9b4d6c42cc01f96000495e948417e
system.runtime.serialization.formatters 4.3.0/files.sum sha512:aa7d5d69e7749f68881770084de064efadc1ef3471b5921db5a317ef2e41bc6b1a6d826e4029d86622a357df7499bbe40c6bfa3a22b7a9cae288426988cc4c2b
system.runtime.serialization.primitives 4.3.0 size:222471
system.runtime.serialization.primitives 4.3.0 sha3-512:6eea107d2469782d22601cd89a0f77ae3290c4b84450d843abd2c9d78822eab38271ba113df923001dabe0dff5c92e0d4dde5497f219073b25a25b18c5991049
system.runtime.serialization.primitives 4.3.0 sha512:fcf73baadf5675029e91f2e6e4a71c305eece3671ef69f49440f9c6da160d7b33f0a73923d652f2987f7668093f74ed83de72b185de2ce6ec6b37c6e821217ae
system.runtime.serialization.primitives 4.3.0/files.sum sha3-512:808a26990f181c7eb0de2b96c855dae48adc83f6b7c7d40bb06f6e5b5c4c3ac6685c1dcbab99d224bf73cee744ef6dc61b2fa538247b421ba43c0a9dc51b2333
system.runtime.serialization.primitives 4.3.0/files.sum sha512:d4c2c93da01125872a40371a46a95c01429880df14361e5f433d90a969b7352cb12d0d8de7ebaec8748eb7fe1606a9852d4d163ef0ddc80e580eaf039b99f2f7
system.xml.xmldocument 4.3.0 size:285212
system.xml.xmldocument 4.3.0 sha3-512:a69b205fabe0dc5c734b7ee8885c0f59baab6fc4a92ed411499bf67c8cf2d7cff0693767394a391742505577c757a8486dbd5cb7aaa81ded8aede5f64ed4db0f
system.xml.xmldocument 4.3.0 sha512:22251b3f16de9aa06e091b24baea1b8c95752f0d22266faf34e1fb76b347b23f7910cdaf567058e23d06b7079961090ca70805070a2491add5da4d0271afd133
system.xml.xmldocument 4.3.0/files.sum sha3-512:4db4d12bd2fcfa66f2b27941d2e15b0dcde2c78dcad159a57e663165bec299bea054b252f525359f8643b26e5c5154060d29c2b4c9495fb0e15caa5b5929e910
system.xml.xmldocument 4.3.0/files.sum sha512:d793b38e89be7bbe564fc70612cb13eb1bffd10245d5cfdc3e4546f8107a939981816e581cd5413f9b3e291a29aaa7b3a3153d1886576af2907515ed72d773e7
```

### Newtonsoft.Json 13.0.3 detached files.sum

[`csharp-example/packages/newtonsoft.json/13.0.3/files.sum`](csharp-example/packages/newtonsoft.json/13.0.3/files.sum)

```text
# nuget-checksum/v1
newtonsoft.json 13.0.3/.signature.p7s size:24497
newtonsoft.json 13.0.3/.signature.p7s sha3-512:ed4e0882b4169567ddf037605bbd782cbf4950ab0a3ecd5853592e2494ead1410c43da03735d898b377e57b58592f1f869d2c30cd24b1dd30cb7573838da9dec
newtonsoft.json 13.0.3/.signature.p7s sha512:922c0c141d7c8ae9c515083915ae651538943062a3a51d89c83020cb1723fc67336524681f5fa56cbcc5fc81198d3d9f9040e6e329579443e443b09671fa921b
newtonsoft.json 13.0.3/LICENSE.md size:1104
newtonsoft.json 13.0.3/LICENSE.md sha3-512:e83b382b64228c0b7f3311033879ff76278d2bd877fb38b083701d64aa51942f3b274c8a5a9df819977358ca8dea63009e676f823c66a26054742b3c664f1981
newtonsoft.json 13.0.3/LICENSE.md sha512:b25e04f59a2b01df173321ffc79f77f49b70032757d04ef84b6d85674fd5cd5dded584f8eb8d3d3a02b6838777d114ecd46d38551e44efb0e08647baea9af4a3
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec size:2413
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec sha3-512:1e93be6bfb10a8e7a7395cc28f78c4dd6eece817755b590f054aae6738792b61d229261929baae424908e9ee660579cda2b8020ddc0be55c6ab71f90b7b61072
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec sha512:323d49f5fdde0c1c1939407e326ba7f802da740edf7de241cc3a87de5681d3c1354b92ebd9bf9f40f23332676b48c2810433eb36ef1d52f74e8265b6ddc35bf1
newtonsoft.json 13.0.3/README.md size:1963
newtonsoft.json 13.0.3/README.md sha3-512:7e396aa3b581569bfa04a2f0b45a5a4dd45a21bef9ebe113001b4362c884b5fb8f19eb2182c5a582de8837164a291a5c46aeb0ac6dca8eac8648c7738963a3a2
newtonsoft.json 13.0.3/README.md sha512:c10132de14eb362d99c518a9150cf5da6b833fbdb5448e05dc6a28790d84b1204ff5a1c388f5ca50ff7a3e6b13852a4ea207772dd3ea9fabb7b42f3fc723be74
newtonsoft.json 13.0.3/[Content_Types].xml size:653
newtonsoft.json 13.0.3/[Content_Types].xml sha3-512:f2b92db55ff4124c75289bf254823a7f46d769d29e343edc1d71026d7b69989e6883317f4b48cd3f216dd09dd835c954c775c299318bf3fa627584516924153d
newtonsoft.json 13.0.3/[Content_Types].xml sha512:5c4f41ba84d38b8b1d18e92d49d3677e74387deb3f3f26878632f05792df6d7e2355f65c805c8332829301025d239fe654d3d74fb68b6ecdc3a09a9168a7fd35
newtonsoft.json 13.0.3/_rels/.rels size:509
newtonsoft.json 13.0.3/_rels/.rels sha3-512:510fad4b8a8bec26f553ceaf1c102eb3d225d82037866d859b0b5f7649d7864c515f358eac0497f7d6c330f5bdda63fe8cf91aed8426bc3c9ee1112c7538bb48
newtonsoft.json 13.0.3/_rels/.rels sha512:1118903a78224c043ed6787713bbf2920e95ac338b0926d26e6d01294880df61324f7d1bc5bc1a4eb495c6f1c1d460c276ce974dacc24fa9b8f4c945bb85b560
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.dll size:580880
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.dll sha3-512:36f24c220eb8e94f3e829a971a7056d2c822fb6aee3766eadc7c823056be266c2dc5d86d99148290343a61c9e70778597f8cbd2eb195098ad76a5c1b0e80838c
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.dll sha512:a3f7df6f4478b3ba98d3a24f974d4bfcf107cadd8193b717380e344225e6b94fe9a1ebccc3821000d24f2e63e78950202d9817d67aefa0eeb806f71dae70d8f5
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.xml size:609898
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.xml sha3-512:afbf4de22480151f58a721306a3592eb321edd652395d9a011f229cd00dff0b03094fdc554202e220c8e6068052c8df963d86546f376d7d8282f8630000d4956
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.xml sha512:43f16626378766d376d6c0338ed925b60336d13d3bb131b295efb8803bf388fb86dded441cd077b7f0e94a676d44112991827c5a776af5f4445ebc385bf5b541
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.dll size:515856
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.dll sha3-512:4e4965ad1b8d30160660694e750222d00b67d64d4f659b50f8567d37dece8a8c868ee0cb001621b9072c1fcf2a5fd3d42259a87e973dc92c621010c314fd435f
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.dll sha512:378b3c4af19be84bd3abfbb622b7a4e09cbaed78b03080c9e80b8c2b421b8b61a8ed5e3c6565b4a530a19865b3191d724128cfcec99315eb542b85cfc16a0e2e
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.xml size:554990
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.xml sha3-512:ba4902e2cd5052f4c0b6a334d6a101b7f30d42de05655bc59297d19eaaa878c7a3e07bfd120e48ce877e1da418cdd0beb978ab5731ed31c48ae7089c073979d4
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.xml sha512:9a2a2f7136aa88eeb65973adac0d4a46e5fbb133b5a656e5da528b0f338946b3bfbae6c4e99613a6d37b7b64776acab45ff65a8ed3b35b354bafe29ef0304bf8
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.dll size:584976
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.dll sha3-512:e65075e5c70cde81d868144a52be44b9b91e0784f3d0e8bf0aa96d122f0e871e1e1c1ac6c5ddaa028f5acb5974dcf45461965193e09b4c18ca2710d9b9082e4a
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.dll sha512:b3e13a9fbb0ec4bfc79aab7a81eb884de1261c2bccd391a31a2f7c6aa547624042094781372c23d862a98847672f89317d5f6f9f035844bee2fd08ad6aa84711
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.xml size:566909
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.xml sha3-512:0f767e98711352cdf9b7ca10e7f10c98487e853b2076df9f172a79ef3373b2f3834034cc9214f07c58f5542bb1d1832d99aa35dfd4c592a9e580c72d217ab31e
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.xml sha512:94d9b930bb57d99a521b43c87e5cba9a3d3540b78249c4af1a5a8d95739f8a8bc3c80cf4cbe6776b71488b9e943e851d398f2241b3bd63bbbf007a3b4ce4896a
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.dll size:711952
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.dll sha3-512:dc52f0c18ef4dcb63d2e34ac93d8e80255f4f0efbb41db3e74acd22b7c106c4b36ab0e0f42d6e12d77d4f66cc0a8a8c8c7f94ed69e091d8987295623efc3986f
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.dll sha512:56eb7f070929b239642dab729537dde2c2287bdb852ad9e80b5358c74b14bc2b2dded910d0e3b6304ea27eb587e5f19db0a92e1cbae6a70fb20b4ef05057e4ac
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.xml size:713541
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.xml sha3-512:ea0bd2e6da811dfa8bf4610938d56408bf376538f411f44602e616381cb26209f49207c753a578c3a1846a8e948f4706c7cc019ecd2f9a3736deb0e951442849
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.xml sha512:7db8aac5ff9b7a202a00d8acebce85df14a7af76b72480921c96b6e01707416596721afa1fa1a9a0563bf528df3436155abc15687b1fee282f30ddcc0ddb9db7
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.dll size:712464
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.dll sha3-512:bb683f05316b3cdbf4af3c6f2d5367eb8387b0c9cbb9803e27da6b60b6e4fd305e48bb525ede6c9233be2fd100d1534f2dd6ef3b8b33d5a50ad20446d238a883
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.dll sha512:6a644bfd4544950ed2d39190393b716c8314f551488380ec8bd35b5062aa143342dfd145e92e3b6b81e80285cac108d201b6bbd160cb768dc002c49f4c603c0b
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.xml size:710990
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.xml sha3-512:66f36300439222867284445caeb9f623a4003c197ec20a1f9e4458f9340a17a2ac018705b570d3f867901b2a15003fc14d8eaf702d447255612dbec9e070006b
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.xml sha512:a1fe79a0b8ebd977472f6bd32fafe7bbc6cf9eeab8d3ef4fa6a7d2ab2a34ce5db423a7c5e81f5254df61c03deb53b03f21b16d4a71ec6d828256f59caa6b7d82
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.dll size:680720
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.dll sha3-512:d0b51c94e312d30d4bcc2d0dc01153697a9dc8d8611e34b44e14f8d02b95b3dd3a656f385c3270b3ef08d3f2bac3c14b177245747208d57e9a51c8d926a9b169
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.dll sha512:21c4c28c26fbc207439dfab1cc22683741e70c07efc92d11b9f50482c0c60bccf6fec7c6860f3eeb30a186b00141647c7fc53aab222260c82675ac9b2e6b8951
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.xml size:692186
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.xml sha3-512:0f76472ad16ef9c40f9488e7111bbd5fcf5eb2975a7f06e8e38ba71630f81287f7ac437fd6c48cca7edb98ff11514aa86ea17c1318fa7e530c786827c6487bf0
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.xml sha512:b289f0d991f283ad5e7bb0e660865be55fc038a535c6b0495482cd32b31201610da04b1c4114191e4ab0bffc78a2432b05b28a69b266d34a2666d33d4c346a6b
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.dll size:699664
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.dll sha3-512:f2a1439d359c468234ba8a901f7993215c6a93ba420d49dee6a767543204f4f7755cdda68f572a18128715874cf8567fcb852b83bbd5733ac5de0705ce932f75
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.dll sha512:32a1f165a8dd73330a480d663b6628f1f916fc04a7e8c7b0b7bd4d4bbadfc28cfa37ede48e19e270ab4fcd74fea404d706d279e081f2228c0f4fc670cf65e739
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.xml size:700392
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.xml sha3-512:96f77529c675b68204d89204bc1627b6970532e49d17a81983d7472f1524452bb0e1d8091072fbf5fc9965aaa3a8a68317d5e4bb5f2a0ffa9925f4c047aa35c1
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.xml sha512:a07f508874c5ef3d767265f15f0bbf5132f4ed3222fe19200ef398638b5d0afb9134f00517a9aa6f3e2541a275fd57e4d4331f324f81f93ffd13497b1c2818e7
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.dll size:705296
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.dll sha3-512:9a47911cfcc8795d856883f8f5ce60adccacf201d68263919aebc838923a3c49e8c0d047e06a36daee117f7a3078b2dd7224b57665939a3fc5c68e30ad1f483b
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.dll sha512:0a6271051ef7b3fa26e66305bc18098890164f26661bf4d53782fa21f88c2a52b118a244df8841e4a176ce7c458fad063b9dff1a90cac2513acd55d1f4712f34
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.xml size:712253
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.xml sha3-512:e84203576daea321eed911c8d2bdb4bbcf2dd9f46fb2ff3aa9baf6d0680239f1608a42909d15592325227a3865686ced71815a7218404e159f9cacabe6e2d9c3
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.xml sha512:d540e8ab4b89d818e686da67b5e61d0fb0833cc70c8474a27781b080221e5897a8d4594fc02e710ec2c76f4b7fe2a62cb8ae07fe53b493c1ffdd648295acb69c
newtonsoft.json 13.0.3/package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp size:729
newtonsoft.json 13.0.3/package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp sha3-512:19bb892f64f824cc44fb7aafb373038aa75b66c4e60cbd60094f6f25ee3991d02678111e7c67706b5eb3a519de87e0939f8bd2e3f39ba90641eef3735e6991bc
newtonsoft.json 13.0.3/package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp sha512:f75973ae808afa822870fd44603bbc5ee43c10de296ac342a963606e377917ad39ec74881c9a9936227956a38bffdbae97d59558d42b5351e8d43cbfe404288e
newtonsoft.json 13.0.3/packageIcon.png size:8956
newtonsoft.json 13.0.3/packageIcon.png sha3-512:567e522669225d192e16150eed2f36f28017a386ee095ed254784141ae2dcb0d87e2f9f150686692c0debba456afb8f452f7a9480c4f38ccfcbf040b4146592e
newtonsoft.json 13.0.3/packageIcon.png sha512:427a4967f8888c2c8f18ed82046b51d260e9d73018473da642869e483572f2b937bd4435d67e7963197478a002acf6304309d4d53f047442bd430445f9a94ba5
```

### Check a full ZIP extraction

Extract Newtonsoft.Json 13.0.3 with `unzip`, copy the detached `files.sum` into the extracted directory and run this command there. The two spaces between the digest and path produce the input format for `sha512sum`.

```sh
sed -nE 's|^newtonsoft.json 13.0.3/(.*) sha512:([0-9a-f]+)$|\2  \1|p' files.sum | sha512sum -c
```

```text
.signature.p7s: OK
LICENSE.md: OK
Newtonsoft.Json.nuspec: OK
README.md: OK
'[Content_Types].xml': OK
_rels/.rels: OK
lib/net20/Newtonsoft.Json.dll: OK
lib/net20/Newtonsoft.Json.xml: OK
lib/net35/Newtonsoft.Json.dll: OK
lib/net35/Newtonsoft.Json.xml: OK
lib/net40/Newtonsoft.Json.dll: OK
lib/net40/Newtonsoft.Json.xml: OK
lib/net45/Newtonsoft.Json.dll: OK
lib/net45/Newtonsoft.Json.xml: OK
lib/net6.0/Newtonsoft.Json.dll: OK
lib/net6.0/Newtonsoft.Json.xml: OK
lib/netstandard1.0/Newtonsoft.Json.dll: OK
lib/netstandard1.0/Newtonsoft.Json.xml: OK
lib/netstandard1.3/Newtonsoft.Json.dll: OK
lib/netstandard1.3/Newtonsoft.Json.xml: OK
lib/netstandard2.0/Newtonsoft.Json.dll: OK
lib/netstandard2.0/Newtonsoft.Json.xml: OK
package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp: OK
packageIcon.png: OK
```

All 24 entries passed. No files were missing.

### Commons day file

This example puts the whole project graph in one sample day file, although the packages were released on different days. Each package has its five `packages.sum` facts with the ID replaced by its SHA-512. The [identifier inputs](csharp-example/checksum-examples.md#identifier-inputs) are listed in day-file order.

[`csharp-example/commons.txt`](csharp-example/commons.txt)

```text
# nuget-commons-day/v1
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3 size:2441966
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3 sha3-512:5eb8ef36384eec609f6881274e928ac1dc70d12f74436b808a6fcad0c2b3deb8397dfb8f818c95cb2c8c2c217937a0fed96dfa8cd8db9e59bcfa8b25e5865578
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3 sha512:99b252bc77d1c5f5f7b51fd4ea7d5653e9961d7b3061cf9207f8643a9c7cc9965eebc84d6467f2989bb4723b1a244915cc232a78f894e8b748ca882a7c89fb92
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3/files.sum sha3-512:53e41510c7ad313b84ba95896a031099ee7562ed0fefbc5cef9afcbdd3e7deabfd49ac40f214a4085e8ee6e0ee1f1236c5e39e6b964e7c0a2e9fa16b1d25580b
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3/files.sum sha512:bccda38ffef65814191cfe3d0ab05a67b9f24a4d780cb4c0aa2330c009b41859a855efd44eff5f7037bec642a30bafb5ed7d18aaaea97c3a0aaef773480e922c
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1 size:293375
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1 sha3-512:970c2b542300b5e77cfc58f5c077fbf7362d8157c4f8c7cb5d577ac83e66fd8dd6730af92b4b436a5c5fa74949965a45c7a4d2d4551551ad201c71772af92ac2
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1 sha512:7f72944ebec565fc9e0624e610e919a2e6fd75af467cbb11fa8237aacb13f5f835cabede762823b5634f88764987c7171a193dd9113e34180d659f6aef3dcad4
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1/files.sum sha3-512:90a869e1834f91ea48fb36cce96b28a026a8552616eb95b3c47c06fcb5d15229bb74bde7f258cb089e9cf26c91958912bfdbbc4e597278e2e5f673eb7be9e5f7
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1/files.sum sha512:42639b7c675e6bd1e7c32c93beae2953ffd7c16d17a081b540d96b3699212497f598d93a4392b85a6b36d247ab0f1a59fee812071b376b770e1a2c642801db77
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1 size:1876612
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1 sha3-512:425e4c01b85da504888954ad77ed509d952fa838051ead1213fdbdeee3451d79f7fb756ad0f516900972da2aceadc5b8d474562c049a22d48adbccfe73fbd450
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1 sha512:8c4707c5f64f3a34e14faa0f8a2ec3cb10b4d785f8fe3aefdcb3eb1d89d5cf7905f58bbd1f56a5c0fc24ffdc355d66505b2cef88c3a8b20b2ea8585f7f92d16c
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1/files.sum sha3-512:8d5ad3b2f12a13c2e252e79934b48443018a16f43ab6bdd144bdbae3b007705cfae9267dca3a882a1091c116cf39f0aa4e1cf8f8f087df10cb454688c3e3eac6
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1/files.sum sha512:ac661844c55d28a694a070b68c2dc21edf654a3327b531cd4e01d51bfb9437a77a59e4893f9e8cf2d94bb1cb08502da6043dd8857a63ecaff0a661e7cbd094ee
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1 size:223531
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1 sha3-512:113fc03d277595ce5140bdd0a5daf430902b6894db86f80f1954560262be9d17965e067a08c4553779f4864ed7ff5ad532b3a7888b3611b55dd1680c980ac452
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1 sha512:59f0fcd3a5f9b80d249b07b2669ff2774bad1c34e630fcbd7723599325c73204a6e2ed449aa3cd18f015c63dc342a086c2b4970792bda9c2e4a0d202e24924fc
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1/files.sum sha3-512:e677f4a2ed2eeaf5e2a1b060614b06d8291a18bf78860471afee8c0e9fc8d36b96bf869d504d4e8c36e25f1cc590ee2b562a84e0dc2b046f007b330920ba6f19
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1/files.sum sha512:dc7d5051608f13566e17426b176a8beae3749ce07dc914be6880823a5b6c7cd5fef2a8b665760d0d395cbc541197557c2daee5d2166b67125242222c4f19a4a4
```

## Python wheel RECORD

`six-1.17.0-py2.py3-none-any.whl` is the wheel for six 1.17.0 from PyPI. Its `RECORD` file has one row for every file in the wheel. A row holds the path, a SHA-256 digest in URL-safe base64 without padding, and the size in bytes. The row for `six-1.17.0.dist-info/RECORD` has an empty digest and size, in the same way that `files.sum` leaves itself out. The other 5 rows matched the files in the wheel, and the wheel has no file without a row.

The SHA-256 of the wheel is `4721f391ed90541fddacab5acf947aa0d3dc7d27b2e1e8eda2be8970586c3274`, which matched the value from the PyPI JSON API. PyPI publishes that archive digest. It does not give a separate digest for the list in that response.

[`python-example/six-1.17.0.dist-info/RECORD`](python-example/six-1.17.0.dist-info/RECORD)

```text
six.py,sha256=xRyR9wPT1LNpbJI8tf7CE-BeddkhU5O--sfy-mo5BN8,34703
six-1.17.0.dist-info/LICENSE,sha256=Q3W6IOK5xsTnytKUCmKP2Q6VzD1Q7pKq51VxXYuh-9A,1066
six-1.17.0.dist-info/METADATA,sha256=ViBCB4wnUlSfbYp8htvF3XCAiKe-bYBnLsewcQC3JGg,1658
six-1.17.0.dist-info/WHEEL,sha256=pxeNX5JdtCe58PUSYP9upmc7jdRPgvT0Gm9kb1SHlVw,109
six-1.17.0.dist-info/top_level.txt,sha256=_iVH_iYEtEXnD8nYGQYpYFUvkUW9sEO1GYbkeKSAais,4
six-1.17.0.dist-info/RECORD,,
```

<!-- END generated examples -->
