# Dependency checksum examples

| Project | Manifest | Checksums |
|---|---|---|
| Go | [go.mod](go-example/go.mod) | [go.sum](go-example/go.sum) |
| Rust | [Cargo.toml](rust-example/Cargo.toml) | [Cargo.lock](rust-example/Cargo.lock) |
| C# | [Example.csproj](csharp-example/Example.csproj) | [Proposed nuget-checksum-v1 examples](csharp-example/checksum-examples.md) |

## Algorithm names

Use these lowercase identifiers in `nuget-checksum-v1`.

| Identifier | Algorithm | Established usage |
|---|---|---|
| `sha512` | SHA-512 (SHA-2 family) | [W3C Subresource Integrity](https://www.w3.org/TR/sri/) uses `sha512` as its SHA-512 token. |
| `sha3-512` | SHA3-512 (SHA-3 family) | [IANA’s Named Information registry](https://www.iana.org/assignments/named-information/named-information.xhtml) lists `sha3-512`. |

Both spellings appear together in [PHP’s list of hash algorithms](https://www.php.net/manual/en/function.hash-algos.php) and in the output of `openssl dgst -list`. Other conventions exist. For example, IANA spells SHA-512 `sha-512`.

## Line order in nuget-checksum-v1 files

These rules apply to `packages.sum` and `files.sum`. Byte order compares UTF-8 byte sequences from the start. The first differing byte decides the order. If one sequence is a prefix of the other, the shorter sequence comes first.

1. Write `# nuget-checksum-v1` as line 1. Write no other comments or blank lines. End every line with LF, including the last.
2. Each subsequent line has the form `<target> <key>:<value>`. Split at the last space to separate the target from the fact. Paths can contain spaces. Split the target into three parts.
   - **ID** is everything before the first space.
   - **Version** starts after that space and ends at the first `/` or the end of the target.
   - **Path** is everything after that first `/`. A package target has no path.
3. Keep all lines for a target adjacent.
4. Compare targets one part at a time. This keeps each package version together with its files.
   1. Compare IDs in byte order.
   2. Compare versions in byte order. Versions are strings, so `10.0.0` comes before `9.0.0`.
   3. For the same ID and version, place the package target before all file targets.
   4. Compare paths in byte order.
5. Within a target, write `size` first, then `sha512`, then `sha3-512`, then any other keys in byte order of the key.
6. Write at most one line for each target and key. Remove identical duplicates. Different values for the same target and key make the file invalid.
7. Every package target in `packages.sum` and every file target in `files.sum` requires a leading `size` line. A file target in `packages.sum`, such as `<id> <version>/files.sum`, carries digest lines only.

## Row order in checksum commons files

Each row has these fields in this order.

```text
<name digest> <name-and-version digest> size:<n> sha512:<d> sha3-512:<d>
```

Compare whole rows in byte order. This orders rows by name digest, then by name-and-version digest.

## Regenerating the C# examples

The [generator](csharp-example/generate.py) restores a temporary copy of the project, downloads archives directly from nuget.org and runs an [independent verifier](csharp-example/verify.sh). See the [verification section](csharp-example/checksum-examples.md#6-verification) for prerequisites, commands and results.

To regenerate the C# examples on Linux, run

```sh
cd csharp-example
python3 generate.py
```

From the repository root, run `python3 -m unittest discover -s csharp-example` to test the ordering rules offline.
