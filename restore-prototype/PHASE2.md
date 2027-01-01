# Phase 2 plan: a real corpus, a real log, real mirrors

Phase 1 measures restore against a local server on loopback, with the network shaped by `netem` and the log lookup modeled by a local `log.sum`. Phase 2 replaces the models with real parts. The aim is to see how the checksum model behaves end to end, including with a fast company mirror, where NuGet can become the bottleneck of a build.

## Goals

- Restore real GitHub repos, unmodified except for their `nuget.config`, against checksum-style packages.
- Use a real log: records, tiles, signed checkpoints and inclusion proofs.
- Measure a real upstream (Azure DevOps) and a real mirror on a 10 GbE LAN.
- Measure a mirror twice: empty, when it has to fetch everything from upstream, and fully populated.
- Split restore time into network, resolution, hashing, extraction and startup, so the numbers show what is left once the network is fast.

## Corpus

- The top 1,200 package IDs on nuget.org, with all of their dependencies.
- Every package version reachable from the three phase 1 projects (2,067 already repacked).
- Repacked with the checksum-exploration repack tool, under their real IDs and versions. Real names are what let real repos restore against the feed.
- Two shapes of `dependencies.sum`, so the two designs are compared on the same corpus:
  - As the spec has it: direct dependencies, with the `files.sum` digest.
  - As in phase 1: transitive, at the lower bound of each range, union across target frameworks.
- Fix the repack format before the first push. Azure DevOps feeds are immutable: a version can't be pushed again with different bytes, even after it is deleted. A format change after that point needs a new feed.

## The log

Follow `nuget-transparency-log-spec.md`:

- C2SP tlog-tiles: a genesis entry, one `nuget-log-package/v1` record for each package version (backfilled records for what predates the log), and daily marks.
- A checkpoint signed with a test note key (ed25519).
- Static endpoints: `/checkpoint`, `/tile/<L>/<N>`, `/tile/entries/<N>`, `/checkpoint/<date>`.
- `/lookup/<id>/<version>` record bundles: the record, its log position, the inclusion proof and the checkpoint.
- Prefer an existing implementation for building the log (Go: transparency-dev/tessera, or `golang.org/x/mod/sumdb/tlog`). The client checks proofs in C#.

## Where the packages live

| Role | What | Notes |
| --- | --- | --- |
| Upstream | A private Azure DevOps feed holding the repacked packages | No upstream sources on the feed. Access for the owner only. The name says it holds repacked test packages. |
| Log | Static files on the LAN host, or beside the feed | Azure DevOps can't host tiles. The log address is separate from the package address, as the spec allows. |
| Mirror | A pull-through mirror on the 10 GbE LAN | Serves packages and relays the log, per `nuget-mirror-cases.md`. |
| Client | The stock SDK (run A) and the prototype client | Always in an isolated environment. See Safety. |

Also restore the same projects from published packages through a second Azure DevOps feed that has nuget.org as its upstream. That gives a stock baseline on the same service.

## Measuring Azure DevOps

Before the runs, characterize the feed:

- Round trip time, redirects (package downloads may redirect to blob storage), HTTP version and connection reuse.
- Throughput for one connection and for many.
- Whether range requests work on the final download URL. Claim 2 (the 64 KiB tail) depends on it. If they don't, say so, and measure the fallback.
- How the authentication round trips add up.

Use the measured figures to shape the phase 1 style local origin, so that the runs that can't use Azure DevOps directly are still comparable.

## Runs

Runs A to H as in phase 1, plus variants that use the log for direct references, against:

1. The Azure DevOps feed directly.
2. An empty mirror on the LAN, with Azure DevOps upstream.
3. The same mirror, fully populated.
4. The populated mirror, shaped to the phase 1 profiles, for comparison.

Each with a client that holds no checkpoint (first run ever), and with one that holds a recent checkpoint.

Projects: the three from phase 1, and a set of real GitHub repos whose restores fall within the corpus.

## What to add to the client

- Record bundle lookup in place of the local `log.sum`: check the proof and the checkpoint signature, keep the last checkpoint, and check consistency on the next run.
- Timers for hashing, extraction and verification.
- Per-host CPU while the runs take place.
- The log's own cost: requests, bytes, waves added and CPU.

## Network

- A 10 GbE link between the mirror and the client. Today fernie has 10 GbE. merritt uses its onboard 2.5 GbE NIC, and its 10 GbE port has no link. goose-trail is capable of 10 GbE and isn't on a 10 GbE link.
- Before the runs, measure every pair of hosts with `scripts/tcpbench.py`, both ways, with 1 and 8 streams.
- The internet link is 2 Gbit/s down and 250 Mbit/s up. From merritt, nuget.org gave 168, 446, 810 and 1,043 Mbit/s with 1, 4, 8 and 24 parallel downloads (measured, 2027-01-01).
- Try a plain static server (nginx, with HTTP/2 and ranges) as the mirror, beside Kestrel, to show that the layout needs no special server.

## Safety

The phase 1 rule was never to upload a repacked package. Phase 2 replaces it with these:

- Push repacked packages only to the private Azure DevOps feed described above. Never to nuget.org or any public feed, and never to a feed with upstream sources or with other consumers.
- Don't add the feed to any user-level or machine-level `nuget.config`. Only the test configs in this repo name it.
- Run every restore in an isolated environment: a container or a scratch `NUGET_PACKAGES`, HTTP cache and plugin cache. A repacked package must never land in a developer's real package cache, renamed or not.
- The mirror serves the LAN only, not the internet.
- Use the test keys only, for the packages and for the log.
- Against nuget.org, send read requests only.
- Don't commit package archives. Commit the tools, scripts, checksum files, log tooling and reports.
- When phase 2 ends, delete the feed, or leave it and record that it exists.

## Azure DevOps setup and first findings (2027-01-01)

Setup, done by an agent on Rich's MacBook:

- A private project, https://dev.azure.com/richlander/ckproto
- Two feeds: `ckproto-repacked`, with no upstreams and empty, and `ckproto-published`, with nuget.org as its only upstream. Rich is the only explicit owner.
- A PAT, `ckproto-merritt-push`: Packaging (Read & write) only, the richlander org only, expiring 2027-01-31 19:17 UTC. It is stored at `merritt:~/.config/ckproto/ado-pat`, mode 600. It replaces an earlier read-only PAT, which was revoked. Project Collection Administrators keep inherited ownership of the feeds, which is built in. No packages are pushed until the repack format is final.

Measured from merritt against `ckproto-published` (read only, newtonsoft.json 13.0.3):

- The service index and the version list are served over HTTP/2. The version list took about 1.0 s cold.
- The first download, which came from the upstream, was served inline: 200, HTTP/2.
- Later downloads answer `303 See Other`, redirecting to Azure Blob storage (`*.blob.core.windows.net`). That host serves HTTP/1.1 only. Every archive costs an extra round trip, and the bodies can't be multiplexed over HTTP/2.
- **Azure Blob ignores suffix ranges.** `Range: bytes=-65536` returns 200 with the whole archive. An explicit range (`bytes=0-1023`) returns 206. nuget.org returns 206 for both forms.

What this means:

- A tail request needs the archive size in order to send an explicit range.
  - With `packages.sum`, which is the normal case after the first restore, every size is known before the first request. The client always sends explicit ranges, and the suffix-range limit doesn't matter.
  - The gap is a first restore, with no `packages.sum` yet. Direct references get their size from the log record, which the client fetches anyway. Packages found through `dependencies.sum` have no size, because those lines carry only the `files.sum` digest.
  - The options for that gap:
    - Add the size to `dependencies.sum` lines. It's free, since the repack tool knows it, and it matches `packages.sum`. This is worth raising in the spec.
    - Look up each package's log record: one more wave and many more requests.
    - Send a suffix range and fall back when the server ignores it. Against Azure Blob, that costs a whole archive per package.
  - In phase 2, measure the first restore with and without sizes in `dependencies.sum`.
- The phase 1 client sends suffix ranges (`client/Program.cs`, the `RangeHeaderValue(null, suffix)` call). Against Azure DevOps, it would silently download whole archives. Phase 2 has to use explicit ranges when the size is known, and detect a 200 reply to a range request.
- Redirects: reuse the redirect URL for the tail and the body (if its signature allows), or pay one extra round trip per package. Measure both.

## OCI registry as a mirror store (measured 2027-01-01)

We may build the mirror on the `registry` image (CNCF Distribution). We tested `registry:3` (image built 2026-12-22) with filesystem storage on loopback. newtonsoft.json 13.0.3 was uploaded as a blob through the OCI API, then fetched from `/v2/<name>/blobs/<digest>`:

- Suffix range `bytes=-65536`: 206, with the correct `Content-Range`.
- Explicit range over the same bytes: 206, byte-identical to the suffix result.
- Several ranges at once: 206 `multipart/byteranges`.
- HEAD with a range: 206.

The trap: with cloud storage drivers (Azure, S3), the registry by default answers blob GETs with a redirect to the storage URL. Behind the Azure driver, suffix ranges are then ignored, as they are on Azure DevOps. Either set `storage.redirect.disable: true`, so the registry serves the bytes itself (and all traffic passes through it), or have the client always send explicit ranges. Test the Azure driver in both modes in phase 2.

Client rule, from this and the Azure DevOps finding: send an explicit range when the size is known, and treat a 200 reply to a range request as "ranges not supported here", not as an error.

### Stock restore through `ckproto-published` (measured 2027-01-01, merritt, about 11:30–12:30 Pacific)

This is run A, the stock SDK 11.0.101 restore, in the same container image, with scratch caches, pointed at the Azure DevOps feed (`scripts/ado-restore.sh`).

- Every run restored the same packages as the ground truth, and every archive's sha512 matched nuget.org's bytes. The exception is medium's cold run: its check didn't run, because a search-pattern bug missed eShop's artifacts folder.
- Cold means the first request for each package, which the feed fetches from its nuget.org upstream. It can be measured only once per package.
- Warm is 5 iterations. Iteration 4 overlapped a blob throughput test, but it isn't an outlier.

| Project | Cold (1 run) | Warm median (min–max) | Local feed A, unshaped | Requests (version lists + archives) |
| --- | --- | --- | --- | --- |
| small | 6.6 s | 2.6 s (2.6–2.8) | 1.0 s | 2 + 2 |
| medium | 16.2 s | 28.9 s (20.1–34.0) | 2.1 s | 95 + 109 |
| large | 42.2 s | 142.8 s (140.4–152.3) | 5.5 s | 432 + 605 (cold: 608, 3 of them retries after 429) |

Warm is slower than cold. Why (measured):

- Cold archives are served inline from `pkgs.dev.azure.com` over HTTP/2. Large took 867 MB in 42 s, about 165 Mbit/s. Three requests got 429 and were retried after about 15 s.
- Warm archives answer `303`, redirecting to Azure Blob (`*.blob.core.windows.net`, probably Central US). That host serves HTTP/1.1 only, with a 66 ms TCP connect time against 14 ms to `pkgs.dev.azure.com`.
- Blob throughput for a 101 MB archive: 7–8 Mbit/s on one stream, 42 Mbit/s on four, 51 Mbit/s on eight.
- The warm large restore moved 867 MB in 142 s, about 49 Mbit/s. That is the blob storage limit. The restore isn't waiting on the number of requests.
- Per request: a warm version list takes 125–155 ms to first byte (14 ms of it network). The archive request takes 140–190 ms just to return the 303, and then the blob adds about 280 ms to first byte.
- There was no throttling in the warm runs.

For comparison, nuget.org from the same host gives 168 Mbit/s on one stream and about 800 Mbit/s on eight.

What this means for the model:

- As an origin, Azure DevOps looks like a slow link with a high cost per request: about 150 ms of server time per API request, plus a redirect, then about 8 Mbit/s per blob stream and about 50 Mbit/s in total. That is slower than the phase 1 20 ms, 100 Mbit/s profile, for both bytes and requests.
- A client that fetches fewer bytes (runs E and H) and fewer waves should gain the most here. A mirror in front of Azure DevOps, even an empty one, should help a lot.
- Use these figures to shape a local origin profile named `ado`: 150 ms per request, a 303 hop, 8 Mbit/s per connection, and 50 Mbit/s in total.
- Repeat at another time of day, and from fernie, before treating the blob limit as fixed. It may depend on the storage account or the region.

## Open questions

- Where does the existing top 1,200 list and its tooling live?
- Which real GitHub repos to add, beyond the phase 1 three.
- Whether the log builder should be an existing Go implementation or our own.
