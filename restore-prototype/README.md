# Restore prototype: fetch from checksum files

This directory measures how much faster a NuGet restore could be if it used checksum files (`files.sum`, `dependencies.sum`, `packages.sum`) to decide what to fetch. The design is in `richlander/nuget-specs`, in `nuget-checksums-as-primitive.md` (the Performance section) and `nuget-package-integrity.md`. Results are in [REPORT.md](REPORT.md), and the next phase is planned in [PHASE2.md](PHASE2.md).

## Contents

| Path | What |
| --- | --- |
| `server/` | Kestrel feed server on 127.0.0.1: TLS, HTTP/1.1 and HTTP/2, range requests, a request log and run markers. It serves the published feed (NuGet v3 layout) and the repacked feed. |
| `client/` | The prototype client (runs B to H). It fetches, checks every file against `files.sum` and every `files.sum` against the digest that named it, extracts into a scratch cache, and records each request. |
| `../repack/SetMode.cs` | `repack --set`: repacks a closure of packages with a transitive `dependencies.sum`. |
| `projects/<name>/` | Per project: ground truth (`ground.json`, `ground.txt`, `files.json`), `packages.sum`, `packages.published.sum`, direct references and SDK version. |
| `sums.tar.xz` | Every repacked package's `files.sum` and `dependencies.sum`, `log.sum` and the package table. It extracts to `sums/` (about 89 MB). |
| `scripts/` | Measurement scripts. See below. |
| `results/` | Raw run records (`runs.jsonl` per profile, with client output in `client-results.tar.xz`), the generated tables and size analysis, and the Azure DevOps runs. |

## Scripts

| Script | Does |
| --- | --- |
| `ground.py` | Extracts the ground truth from a stock restore's assets files and HTTP cache. |
| `build-store.py` | Builds the published feed from the stock client's HTTP cache. |
| `prepare-inputs.py` | Writes each project's `packages.sum` and client inputs. |
| `make-certs.sh` | Generates a test CA and server certificate. Test keys only; not committed. |
| `container.sh` | Runs inside the container as root: trusts the test CA, applies the `netem` profile on loopback, starts the server, then runs a command as uid 1000. |
| `run-batch.sh` | Runs A to H for the given projects and iterations inside the container. Iteration 0 fills caches and is discarded. |
| `measure.sh`, `followup*.sh`, `nugetorg.sh` | The queued measurement pipeline used on fernie. |
| `check-shaping.sh` | Checks a profile's round trip and throughput. |
| `analyze.py` | Writes the report tables from the results (`BATCH=policy-` for the policy batch). |
| `sizes.py` | Bytes by folder, selected against unused, and the modeled size policies. |
| `ado-restore.sh`, `ado-probe.sh` | Stock restore through an Azure DevOps feed, and latency and redirect probes. The PAT is read from `~/.config/ckproto/ado-pat`. |
| `tcpbench.py`, `wan.sh` | Throughput between machines, and parallel downloads from nuget.org. |

## Reproducing

1. Build the image, `local/ckproto:1`: `mcr.microsoft.com/dotnet/sdk:11.0-azurelinux4.0` with `iproute`, `iproute-tc`, `util-linux`, `procps-ng` and `which`.
2. Clone the projects at the commits in REPORT.md, and run the stock restores for the ground truth (`ground.py`).
3. Build the published feed (`build-store.py`). Repack with `repack --set SET_FILE OUTPUT` (the set is `sums/repack-set.txt`). Run `prepare-inputs.py`.
4. Build `server/` and `client/` with `dotnet build -c Release`. Run `make-certs.sh`.
5. Run `measure.sh` (see the header of each script for its arguments). Summarize with `analyze.py` and `sizes.py`.

## Safety

Repacked packages have the same IDs and versions as published ones, with different bytes.

- Serve them on loopback only, inside containers with `--network none`.
- Use scratch package and HTTP caches for every run, so a repacked package never lands in a real cache.
- Never upload them, except to the private feed and under the rules in PHASE2.md.
- Send only read requests to nuget.org.
- Don't commit archives or keys.
