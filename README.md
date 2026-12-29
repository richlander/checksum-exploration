# Dependency checksum examples

| Project | Manifest | Checksums |
|---|---|---|
| Go | [go.mod](go-example/go.mod) | [go.sum](go-example/go.sum) |
| Rust | [Cargo.toml](rust-example/Cargo.toml) | [Cargo.lock](rust-example/Cargo.lock) |
| C# | [Example.csproj](csharp-example/Example.csproj) | [Proposed nuget-checksum-v1 examples](csharp-example/checksum-examples.md) |

The C# examples use a proposed format. The [generator](csharp-example/generate.py) restores a temporary copy of the project, downloads archives directly from nuget.org and runs an [independent verifier](csharp-example/verify.sh). See the [verification section](csharp-example/checksum-examples.md#6-verification) for prerequisites, commands and results.

To regenerate the C# examples on Linux, run

```sh
cd csharp-example
python3 generate.py
```
