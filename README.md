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

The current C# examples use the earlier spelling `sha2-512`. [OpenSSL](https://docs.openssl.org/3.5/man7/EVP_MD-SHA2/#identities) recognizes `SHA2-512` and `SHA512` as names for the same algorithm. Changing the spelling in `files.sum` changes the bytes of that file, so its digest in `packages.sum` must be recomputed.

## Regenerating the C# examples

The [generator](csharp-example/generate.py) restores a temporary copy of the project, downloads archives directly from nuget.org and runs an [independent verifier](csharp-example/verify.sh). See the [verification section](csharp-example/checksum-examples.md#6-verification) for prerequisites, commands and results.

To regenerate the C# examples on Linux, run

```sh
cd csharp-example
python3 generate.py
```
