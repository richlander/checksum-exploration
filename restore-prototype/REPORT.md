# Restore from checksum files: interim report

**Status: interim, 2027-01-01 15:00 Pacific.** Three of the six local network profiles are measured. The rest are running on fernie or queued. [What is still coming](#what-is-still-coming) lists them. The numbers here won't change when the rest land, with one exception: the 100 ms, 20 Mbit/s rows for the large project have 4 of 5 iterations so far.

Every figure is marked **(M)** for measured or **(E)** for estimated or modeled. Figures in tables are measured unless they are marked otherwise.

## In brief

- **Fetching only the files restore selects (E) gives the most, under every profile measured.** For the large project it is 48% faster than stock restore unshaped, 54% at 20 ms and 100 Mbit/s, and 55% at 100 ms and 20 Mbit/s **(M)**. It receives 390 MB where stock restore receives 867 MB **(M)**. It takes the set of selected files from the ground truth. A real client would have to compute it.
- **Fetching the exact list in `packages.sum` (B) is a steady win that needs no graph walk**: 28% faster for the large project on both shaped profiles, and 18–24% for the medium project **(M)**. HTTP/1.1 against HTTP/2 makes no measurable difference on loopback **(M)**.
- **A first restore from a transitive `dependencies.sum` that is the union across target frameworks (C, D) loses badly** once the network is shaped: 2.7 times stock restore for the large project, 2.3 times for the medium one, and up to 8 times for the small one **(M)**. The union pulls in `netstandard1.x`, the old `System.*` packages and the UWP/.NET Native closures. The large project fetches 1,910 package versions, of which restore uses 468 **(M)**.
- **Skipping what is present (F) works**: with half the direct references cached, F sends 80% fewer bytes than D and beats stock restore by 45–46% for the large project on the shaped profiles **(M)**. It starts from D's inflated list, so it carries D's problem at a smaller scale.
- **Metadata first works as a second connection.** At 20 ms and 100 Mbit/s, E's last tail arrives at 24.2 s of a 36.0 s run for the large project **(M)**. D spends 115 MB on tails for 1,925 packages, because its list is the union **(M)**.
- **One 64 KiB tail request covers almost every package**: 2 of the 468 packages the large project uses don't fit, and 14 of all 2,067 repacked packages, most of them .NET Native **(M)**.
- **On a fast mirror, the local work is most of a restore.** With a full cache and no downloads, stock restore of the large project still takes 1.79 s of wall time **(M)**. Adding that to the fetch-only runs leaves B about level with stock restore unshaped, and E 16% faster **(E)**.
- **Azure DevOps as an origin is far slower than any profile we shaped.** A warm stock restore of the large project through an Azure DevOps feed with nuget.org as its upstream took 143 s, because archives come from Azure Blob storage at about 50 Mbit/s in total and 8 Mbit/s per connection **(M)**.

## What was run

### Projects

| Project | Repository and commit | Restore input | Packages in restore |
| --- | --- | --- | --- |
| Large | Squidex, `a8244f3b2a9d56f11d9b9a4222036662b8e3d1eb` | `backend/Squidex.slnx` | 468 |
| Medium | dotnet/eShop, `f75cb1d7f56b6a65dbe0eb578a3e8317a542d6bd` | `src/WebApp/WebApp.csproj` | 97 |
| Small | `dotnet new webapi` from SDK 11.0.101 (source in `projects/small/template/`) | `template_webapi.csproj` | 2 |

- All three use SDK 11.0.101 and restore only from nuget.org. Restores run with `NuGetAudit=false`.
- eShop pins transitive packages with central package management. Squidex's graph is 11 levels deep, eShop's 8 and the template's 2.

### Setup

1. **Ground truth.** A stock restore of each project into empty caches, in the measurement container. Its `project.assets.json` files give the packages and the files restore selects (`projects/*/ground.json`, `files.json`).
2. **Published feed.** Built from the stock client's HTTP cache, with the exact response bytes: 691 archives and 471 version lists. Stock restore against it reproduces the ground truth, including the sha512s, with no 404s.
3. **Repacked feed.** The repack tool in this repository, in a new `--set` mode (`repack/SetMode.cs`):
   - It starts from 560 roots: every package in the ground truth and every direct reference.
   - It expands them at the lower bound of each range, taking the union across target frameworks, to 2,067 package versions in 27 layers.
   - Each package is repacked as a checksum-style package with a transitive `dependencies.sum`, listing the `files.sum` digest of every package under it. `files.sum` is regenerated after that, since it covers `dependencies.sum`.
   - The result is 1.2% larger than the originals. The checksum files are in `sums.tar.xz`, and each project's `packages.sum` is in `projects/`.
4. **Server** (`server/`). Kestrel on 127.0.0.1 only, with TLS using a test CA, HTTP/1.1 and HTTP/2, and range requests. It logs every request.
5. **Client** (`client/`). A C# command-line tool for runs B to H. It checks every file against its `files.sum` line (size, SHA-512 and SHA3-512), and every `files.sum` against the digest in `packages.sum` or in the `dependencies.sum` that named it. It extracts into a scratch cache and records every request.
6. **Network.** Every run is in a container with no network (`--network none`). `netem` on its loopback interface adds half the round trip in each direction and limits the rate, in the kernel, on real TCP and TLS.

| Profile | Round trip | Rate | Status |
| --- | --- | --- | --- |
| No shaping | about 0.05 ms | several Gbit/s, CPU bound | measured |
| 20 ms, 100 Mbit/s | 20 ms | 100 Mbit/s | measured |
| 100 ms, 20 Mbit/s | 100 ms | 20 Mbit/s | measured; large has 4 of 5 iterations |
| 20 ms, 1 Gbit/s | 20 ms | 1 Gbit/s | queued |
| 1 ms, 1 Gbit/s (a fast company mirror) | 1 ms | 1 Gbit/s | queued |

- **Host.** fernie: 16 CPUs, 123 GB of RAM, Docker 29.1.3, idle apart from these runs.
- **Iterations.** Iteration 0 of each batch only fills caches and is discarded. Iterations 1 to 5 rotate the order of the runs. Tables show the median and the min–max.
- **Errors.** 367 runs were recorded. There were 0 nonzero exits and 0 check errors (`files.sum`, archive digests, 404s) **(M)**.

### Runs

| Run | What it does |
| --- | --- |
| A | Stock `dotnet restore` against the published feed, with empty package and HTTP caches. MSBuild node reuse and the MSBuild server are turned off. |
| A, resolution only | A with a full package cache and `--force`, so restore resolves again and fetches nothing. Only in the unshaped profile. |
| B | Reads `packages.sum` and requests every archive in full, in parallel. Variants: HTTP/1.1, and published archives with `files.sum` generated on the fly. |
| C | Starts from the direct references. It requests their tails, takes the union of their `dependencies.sum` files, and requests every archive in full. |
| D | As C, but tails go first, on a separate connection, with bodies alongside. |
| E | As D, but bodies are only the byte ranges of the files restore selects. |
| F | As D, with the cache holding everything under every other direct reference, and a record under the SHA-512 of each of their `dependencies.sum` files, taken from the `files.sum` line. |
| G, H | Fetch policies by size (see [Sizes and policies](#sizes-and-policies)). Queued. |

- The direct references' digests come from a local `log.sum`, which models a log lookup at no cost.
- The client uses up to 64 parallel requests per connection.
- Waves are the longest chain of requests in which one had to finish before the next could be sent. For A they are estimated as 1 + 2 × graph depth: 23, 17 and 5 **(E)**.

## Results

Each cell shows the median wall time, then the change against A. The full tables, with requests, bytes, waves and last tail and body times, are in [`results/interim-tables.md`](results/interim-tables.md).

### Large (Squidex, 468 packages)

| Run | No shaping | 20 ms, 100 Mbit/s | 100 ms, 20 Mbit/s (4 iterations) | Bytes received | Requests: lists / metadata / bodies | Waves |
| --- | --- | --- | --- | --- | --- | --- |
| A | 5.49 s | 77.9 s | 378.3 s | 867.4 MB | 433 / 0 / 605 | 23 **(E)** |
| B | 3.50 s (−36%) | 56.2 s (−28%) | 272.6 s (−28%) | 626.3 MB | 0 / 0 / 468 | 1 |
| C | 8.75 s (+59%) | 209.4 s (+169%) | 1,038.1 s (+174%) | 2.4 GB | 0 / 164 / 1,910 | 3 |
| D | 9.13 s (+66%) | 208.7 s (+168%) | 1,034.2 s (+173%) | 2.4 GB | 0 / 1,925 / 1,521 | 5 |
| E | 2.83 s (−48%) | 36.0 s (−54%) | 171.8 s (−55%) | 390.4 MB | 0 / 1,925 / 418 | 4 |
| F | 3.09 s (−44%) | 42.7 s (−45%) | 205.0 s (−46%) | 468.0 MB | 0 / 360 / 308 | 3 |

### Medium (eShop WebApp, 97 packages)

| Run | No shaping | 20 ms, 100 Mbit/s | 100 ms, 20 Mbit/s | Bytes received | Requests: lists / metadata / bodies | Waves |
| --- | --- | --- | --- | --- | --- | --- |
| A | 2.07 s | 9.60 s | 39.9 s | 83.9 MB | 96 / 0 / 109 | 17 **(E)** |
| B | 0.91 s (−56%) | 7.34 s (−24%) | 32.8 s (−18%) | 72.7 MB | 0 / 0 / 97 | 1 |
| C | 1.29 s (−38%) | 19.1 s (+99%) | 92.5 s (+132%) | 210.6 MB | 0 / 26 / 492 | 2 |
| D | 1.58 s (−24%) | 19.0 s (+98%) | 91.8 s (+130%) | 208.8 MB | 0 / 492 / 428 | 3 |
| E | 0.37 s (−82%) | 3.96 s (−59%) | 18.5 s (−54%) | 39.3 MB | 0 / 492 / 92 | 3 |
| F | 0.63 s (−70%) | 7.37 s (−23%) | 35.1 s (−12%) | 78.7 MB | 0 / 141 / 132 | 3 |

### Small (webapi template, 2 packages)

| Run | No shaping | 20 ms, 100 Mbit/s | 100 ms, 20 Mbit/s | Bytes received |
| --- | --- | --- | --- | --- |
| A | 0.99 s | 1.42 s | 2.78 s | 978 KB |
| B | 0.19 s (−81%) | 0.51 s (−64%) | 1.50 s (−46%) | 956 KB |
| C | 0.91 s (−8%) | 5.19 s (+265%) | 22.2 s (+698%) | 47.2 MB |
| D | 0.95 s (−4%) | 5.17 s (+264%) | 22.3 s (+703%) | 47.1 MB |
| E | 0.24 s (−76%) | 1.24 s (−13%) | 5.22 s (+88%) | 8.2 MB |
| F | see note | see note | see note | 0 B |

- The template has one direct reference, and everything under it counts as cached in F. So F fetches nothing, and its time is only the check of the cache record.
- E loses at 100 ms because it asks for 135 tails to find 2 packages.

### Stock restore: requests, and the cost of resolution alone

- **Requests.** For the large project, A sent 4 service index requests, 429 version lists, 0 nuspec requests and 605 archive requests **(M)**. It downloads whole archives to read the nuspecs (`RemoteV3FindPackageByIdResource`), so 137 archives are versions that restore doesn't use in the end (about 250 MB) **(M)**. It opened 141 HTTP/1.1 connections **(M)**. For the medium project, the counts are 1, 95, 0 and 109, over 26 connections **(M)**.
- **Resolution alone.** With a full cache and the no-op check turned off, stock restore sends 0 requests. It takes:

| Project | Wall time | RestoreTask | Cold A, unshaped: wall / RestoreTask |
| --- | --- | --- | --- |
| Large | 1.79 s | 491 ms | 5.49 s / 4.19 s |
| Medium | 1.23 s | 271 ms | 2.07 s / 1.09 s |
| Small | 0.79 s | 234 ms | 0.99 s / 0.45 s |

All figures in that table are **(M)**. The rest of the wall time is CLI startup and MSBuild evaluation.

- **The split.** Unshaped, for the large project:
  - about 1.3 s of wall time is startup and evaluation;
  - about 0.5 s is resolution and writing assets;
  - the remaining 3.7 s or so is network, extraction and hashing in the restore task.

  All three are **(E)**, derived from the measured times above. Shaped, the network is almost all of it: RestoreTask is 76.5 s of 77.9 s at 20 ms and 100 Mbit/s **(M)**.

### Fetch only, not a full restore

- Runs B to H fetch, check and extract. They don't evaluate projects, resolve, or write `project.assets.json`.
- A fair full-restore estimate adds A's resolution-only wall time to them **(E)**:

| Project, profile | A | B + 1.79 s | E + 1.79 s |
| --- | --- | --- | --- |
| Large, unshaped | 5.49 s | 5.3 s (−4%) | 4.6 s (−16%) |
| Large, 20 ms and 100 Mbit/s | 77.9 s | 58.0 s (−26%) | 37.8 s (−52%) |

  The shaped conclusions hold. On a fast mirror, the local work is the bottleneck, which is the point of the 1 ms, 1 Gbit/s profile still to come.
- The prototype's own CPU cost is in these times. Unshaped, B checks 626 MB, with SHA-512 and SHA3-512 over every file, and extracts it in 3.5 s **(M)**. Checking published archives, where `files.sum` has to be generated first (Bpub), takes 5.9 s **(M)**.

### Against the ground truth

| Project | Run | Packages with bodies | Fetched, not used | Used, not fetched | IDs at more than one version in C's list |
| --- | --- | --- | --- | --- | --- |
| Large | C, D | 1,910 | 1,442 (1.8 GB) | 0 | 312 |
| Large | E | 462 | 0 | 0 | |
| Large | F | 360 | 225 (127 MB) | 0 | |
| Medium | C, D | 492 | 396 | 1 | 76 |
| Medium | E | 96 | 0 | 1 | |
| Small | C, D | 135 | 133 | 0 | 11 |

- The medium project's one miss is `asp.versioning.http 10.2.3`. It is a central package management transitive pin, which a walk that starts from the direct references never sees.
- E requests bodies only for packages with selected files, so 6 large packages with nothing selected get only a tail.

### Tails

| Set | Packages | Don't fit in 64 KiB | Largest tail |
| --- | --- | --- | --- |
| All repacked | 2,067 | 14 | 234.7 KB |
| Large, used | 468 | 2 (openiddict 7.10.1, openiddict.aspnetcore 7.10.1) | 80.2 KB |
| Medium, used | 97 | 0 | 48.0 KB |
| Small, used | 2 | 0 | 24.5 KB |

All figures in the table are **(M)**. Of the 14, 12 are .NET Native or UWP packages, which the union across target frameworks pulls in.

## Sizes and policies

These figures are computed from the repacked archives and the ground truth, with no network (`scripts/sizes.py`; full output in [`results/interim-sizes.md`](results/interim-sizes.md)).

- **How much of the archive bytes restore uses:** 45% for the large project (280 of 626 MB), 13% for medium and 48% for small **(M)**.
- **Where the unused bytes are:** most are `lib/<tfm>` copies for other target frameworks (267 MB in the large project) and `tools` **(M)**.
- **`runtimes/`:** a portable app selects almost all of it (185 MB in the large project). With `RuntimeIdentifier=linux-x64`, the large project would use 21% of its bytes **(E)**.
- **Files E, G and H may miss:** build files in 22 large-project packages (39 MB) and 12 medium-project packages (30 MB) refer to files that aren't selected. That's an upper bound on what those runs could miss. Most of it is `grpc.tools` (28.7 MB), where a Linux build needs only `tools/linux_x64`, 4.9 MB **(M)**.
- **Modeled policies for the large project** **(E)**:

| Policy | Requests | Bytes |
| --- | --- | --- |
| Whole archives (B) | 468 | 626 MB |
| Tail, then the rest (D) | 855 | 616 MB |
| Tail, then selected files (E) | 888 | 304 MB |
| Whole if ≤ 256 KiB; otherwise tail, then the rest if ≤ 256 KiB or ≥ 50% used, otherwise ranges (the H default) | 728 | 320 MB |

- The H policy gets within 5% of E's bytes with 160 fewer requests, and H matched the model exactly in its trial run **(M)**. The measured G and H runs are queued.

## Azure DevOps as an origin

Measured from merritt on 2027-01-01, with `scripts/ado-restore.sh` and `scripts/ado-probe.sh`:

- The setup is a private feed in the `richlander` org, with nuget.org as its only upstream.
- A is the stock restore, in the same container, with scratch caches.
- Every run restored the ground-truth packages, and every archive's sha512 matched nuget.org's. Medium's cold run wasn't checked, because of a search-pattern bug fixed before the warm runs.

| Project | Cold (first request to the feed, 1 run) | Warm median of 5 (min–max) | Local feed A, unshaped |
| --- | --- | --- | --- |
| Small | 6.6 s | 2.6 s (2.6–2.8) | 0.99 s |
| Medium | 16.2 s | 28.9 s (20.1–34.0) | 2.07 s |
| Large | 42.2 s | 142.8 s (140.4–152.3) | 5.49 s |

**Warm is slower than cold:**
- **Cold:** the feed serves each archive inline over HTTP/2 while it saves it from the upstream. The large project took about 165 Mbit/s, with three 429 responses, each retried after about 15 s **(M)**.
- **Warm:** every archive request answers `303` and redirects to Azure Blob storage. That host serves HTTP/1.1 only, and is about 66 ms away, against 14 ms to `pkgs.dev.azure.com` **(M)**.
- **Blob throughput:** 7–8 Mbit/s on one connection, and 51 Mbit/s with 8 parallel downloads **(M)**. The warm large restore moved 867 MB at about 49 Mbit/s, which is that limit.
- **Per request:** each API call costs 125–190 ms to the first byte **(M)**.
- **For comparison:** from the same host, nuget.org gives 168 Mbit/s on one connection, and about 1 Gbit/s over 24 **(M)**.

**What this means:**
- **Ranges:** Azure Blob ignores suffix ranges. `Range: bytes=-65536` returns the whole archive, while an explicit range works **(M)**.
  - With `packages.sum`, the size of every archive is known, so the client can always send explicit ranges.
  - On a first restore, packages found through `dependencies.sum` have no known size. Adding the size to `dependencies.sum` lines would fix that.
- **OCI registry:** the OCI `registry:3` image, with filesystem storage, honors both range forms **(M)**. With a cloud storage driver it redirects to storage by default, which brings the problem back.

## Cross-check with the other prototype

An independent prototype, written in Go and run on goose-trail against Orleans, Semantic Kernel and the template, is in `richlander/nuget-specs` (`REPORT.md`, `restore-prototype/`).

**It agrees with this report:**
- E gives the most, and B is a steady win.
- C and D lose because of the union across target frameworks.
- Tails at a higher priority arrive early, and almost every tail fits in 64 KiB.
- Its large D took 189 s at 20 ms and 100 Mbit/s; ours took 209 s.

**Four differences matter when reading its figures against A:**
1. Its stock restores against nuget.org, and its resolution-only runs, are timed at `-v diag`. Its local-feed A is timed at `-v q`. Diagnostic logging inflates A, which is why its resolution-only restore (9.2 s) takes longer than its cold local restore (6.1 s).
2. It runs A with `--no-http-cache -p:RestoreNoCache=true`, where the prompt asked for an empty HTTP cache. That may explain the duplicate archive downloads it reports. Ours shows none.
3. It shapes the network inside the server: a delay per response and a shared rate, over unencrypted HTTP. There's no TCP or TLS setup and no slow start, so it understates what A's many HTTP/1.1 connections cost.
4. Its resolver picks the highest version per ID, and missed 18 packages for Orleans.

Its nuget.org runs of B at parallelism 4, 8 and 16 complement ours, which use parallelism 8 only.

## What the prototype leaves out

| Left out | What it would add | Figures |
| --- | --- | --- |
| MSBuild evaluation, CLI startup, resolution, writing assets | About the resolution-only time: 1.79, 1.23 and 0.79 s | **(E)** from **(M)** |
| Computing the selected files (E, G, H) | Small calculation from the nuspec and the `files.sum` file list, which the tail already has. Build files that refer to unselected folders need a rule (up to 39 MB for the large project) | **(E)** |
| Per-framework resolution, instead of the union | Required before C and D can win. It needs per-framework lists in `dependencies.sum`, or resolution over the tails before fetching bodies (+1 wave or more) | **(E)** |
| Log lookups for direct references | About 1 round trip, plus proof checking | **(E)** |
| Central package management pins and floating versions | A version list or tail for each, +1 wave | **(E)** |
| `runtime.json` fallback, and writing `.nupkg` and `.nupkg.metadata` to the cache | Small | **(E)** |

## What is still coming

Phase 1 is still running on fernie. It should finish this evening:

- [ ] **100 ms, 20 Mbit/s:** the last iteration of the large project.
- [ ] **20 ms, 1 Gbit/s:** runs A to F.
- [ ] **nuget.org itself:** A, and B with plain GETs at parallelism 8, over HTTP/1.1, 3 rounds each. This is the one result that applies today.
- [ ] **Size policies:** runs G and H, with B and E beside them, in all four shaped profiles.
- [ ] **1 ms, 1 Gbit/s (a fast company mirror):** runs A to F, then G and H.
- [ ] **The final `REPORT.md`:** every profile, answers to the prompt's questions, and the Azure DevOps and mirror sections.

Phase 2 is planned in [`PHASE2.md`](PHASE2.md):

- A corpus of the top 1,200 nuget.org packages with all their dependencies, repacked under their real IDs and versions.
- A real tiled log with signed checkpoints and record bundles.
- Azure DevOps as an upstream, behind an empty mirror and then a fully populated one, on a 10 GbE LAN.
- Client timers for hashing and extraction.
- Sizes in `dependencies.sum` lines.

## Safety

- Repacked packages have been served on loopback only, inside containers with no network, and from scratch caches only.
- Nothing repacked has been uploaded. The Azure DevOps runs used published packages through a private feed.
- Requests to nuget.org are reads only.
- The test CA and its keys are generated by `scripts/make-certs.sh` and aren't committed.
- No archives are committed.
