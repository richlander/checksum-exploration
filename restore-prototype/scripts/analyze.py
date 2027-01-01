#!/usr/bin/env python3
"""Summarize measured runs into Markdown tables.

usage: analyze.py SCRATCH OUT.md

Reads SCRATCH/results/<profile>/runs.jsonl, the client's JSON for each run,
SCRATCH/logs/server-*.jsonl (the server's request log, with run markers),
SCRATCH/inputs/<project>/ and SCRATCH/repack-out/sums/packages.tsv.
Iteration 0 only prepares caches and is excluded.
"""
import collections
import csv
import glob
import json
import os
import re
import statistics
import sys

scratch, out_path = sys.argv[1], sys.argv[2]
PROFILES = ["none", "rtt1-1gbit", "rtt20-1gbit", "rtt20-100mbit", "rtt100-20mbit"]
PROFILE_NAMES = {"none": "No shaping", "rtt1-1gbit": "1 ms, 1 Gbit/s", "rtt20-1gbit": "20 ms, 1 Gbit/s", "rtt20-100mbit": "20 ms, 100 Mbit/s", "rtt100-20mbit": "100 ms, 20 Mbit/s"}
PROJECTS = ["large", "medium", "small"]
RUNS = ["A", "Aresolve", "B", "Bpub", "B11", "C", "D", "E", "F", "G", "H"]
RUN_NAMES = {
    "A": "A. Baseline, cold", "Aresolve": "A. Resolution only (full cache, --force)",
    "B": "B. From packages.sum", "Bpub": "B. From packages.sum, published archives",
    "B11": "B. From packages.sum, HTTP/1.1", "C": "C. First restore", "D": "D. Two streams",
    "E": "E. Only what is used", "F": "F. Partly present",
    "G": "G. Policy by size, first restore", "H": "H. Policy by size, from packages.sum",
}
BATCH = os.environ.get("BATCH", "")


def med(xs):
    return statistics.median(xs) if xs else None


def spread(xs):
    return (min(xs), max(xs)) if xs else (None, None)


def fmt_ms(x):
    return "—" if x is None else (f"{x/1000:.2f} s" if x >= 1000 else f"{x:.0f} ms")


def fmt_time(xs):
    if not xs:
        return "—"
    lo, hi = spread(xs)
    return f"{fmt_ms(med(xs))} ({fmt_ms(lo)}–{fmt_ms(hi)})"


def fmt_bytes(x):
    if x is None:
        return "—"
    for unit, size in (("GB", 1e9), ("MB", 1e6), ("KB", 1e3)):
        if abs(x) >= size:
            return f"{x/size:.1f} {unit}"
    return f"{x:.0f} B"


# Server request log, split by run markers.
server = collections.defaultdict(list)
for f in sorted(glob.glob(os.path.join(scratch, "logs", "server-*.jsonl"))):
    cur = None
    for line in open(f):
        r = json.loads(line)
        if "mark" in r:
            cur = r["mark"][:-6] if r["mark"].endswith("-start") else None
            continue
        if cur:
            server[cur].append(r)


def a_requests(rid):
    rs = server.get(rid, [])
    c = collections.Counter()
    for r in rs:
        p = r["path"]
        kind = ("index" if p.endswith("/v3/index.json") else "list" if p.endswith("/index.json")
                else "nuspec" if p.endswith(".nuspec") else "archive" if p.endswith(".nupkg") else "other")
        c[kind] += 1
        c["bytes"] += max(r["bytes"], 0)
        c["404"] += r["status"] == 404
    return c


def restore_task_ms(log):
    if not os.path.exists(log):
        return None
    m = re.search(r"^\s+(\d+) ms\s+RestoreTask\s", open(log, errors="replace").read(), re.M)
    return int(m.group(1)) if m else None


rows = collections.defaultdict(list)  # (profile, project, run) -> list of records
for profile in PROFILES:
    path = os.path.join(scratch, "results", BATCH + profile, "runs.jsonl")
    if not os.path.exists(path):
        continue
    for line in open(path):
        r = json.loads(line)
        if r["iter"] == 0:
            continue
        rid = f"{profile}-{r['project']}-{r['run']}-{r['iter']}"
        base = os.path.join(scratch, "results", BATCH + profile, rid)
        r["client"] = json.load(open(base + ".json")) if os.path.exists(base + ".json") else None
        if r["run"].startswith("A"):
            r["server"] = a_requests(rid)
            r["restore_task_ms"] = restore_task_ms(base + ".log")
        rows[(profile, r["project"], r["run"])].append(r)

tails = {r["target"]: r for r in csv.DictReader(open(os.path.join(scratch, "repack-out", "sums", "packages.tsv")), delimiter="\t")}
inputs = {p: {
    "ground": [l for l in open(os.path.join(scratch, "inputs", p, "ground.txt")).read().split("\n") if l],
    "direct": [l for l in open(os.path.join(scratch, "inputs", p, "direct.txt")).read().split("\n") if l],
} for p in PROJECTS}

out = []
w = out.append
errors = 0
failures = 0
for key, rs in rows.items():
    for r in rs:
        failures += r["exit"] != 0
        if r["client"]:
            errors += r["client"]["error_count"]
        if r["run"].startswith("A"):
            errors += r["server"]["404"]

w(f"Runs: {sum(len(v) for v in rows.values())} recorded. Nonzero exits: {failures}. "
  f"Check errors (files.sum, archive digests, 404s): {errors}.\n")


def cell_requests(r, run):
    if run.startswith("A"):
        s = r["server"]
        return s["index"] + s["list"], s["nuspec"], s["archive"]
    req = r["client"]["requests"]
    return 0, req.get("meta", 0), req.get("body", 0)


def received(r, run):
    if run.startswith("A"):
        return r["server"]["bytes"]
    return sum(r["client"]["bytes"].values())


for project in PROJECTS:
    for profile in PROFILES:
        present = [run for run in RUNS if rows.get((profile, project, run))]
        if not present:
            continue
        w(f"\n#### {project}, {PROFILE_NAMES[profile]}\n")
        w("| Run | Wall time, median (min–max) | Requests: lists / metadata / bodies | Bytes received: metadata / bodies | On the wire | Waves | Last tail | Last body |")
        w("| --- | --- | --- | --- | --- | --- | --- | --- |")
        d_rows = rows.get((profile, project, "D"), [])
        d_bytes = med([received(r, "D") for r in d_rows]) if d_rows else None
        d_reqs = med([sum(cell_requests(r, "D")) for r in d_rows]) if d_rows else None
        for run in present:
            rs = rows[(profile, project, run)]
            walls = [r["wall_ms"] for r in rs]
            reqs = [cell_requests(r, run) for r in rs]
            req = tuple(int(med([x[i] for x in reqs])) for i in range(3))
            rec = med([received(r, run) for r in rs])
            if run.startswith("A"):
                split = f"{fmt_bytes(rec)} (archives serve both)"
            else:
                split = (f"{fmt_bytes(med([r['client']['bytes'].get('meta', 0) for r in rs]))} / "
                         f"{fmt_bytes(med([r['client']['bytes'].get('body', 0) for r in rs]))}")
            wire = med([r["lo_bytes"] for r in rs])
            if run.startswith("A"):
                waves = "—"
                last_tail = last_body = "—"
            else:
                waves = str(int(med([r["client"]["waves"] for r in rs])))
                last_tail = fmt_time([r["client"]["last_tail_ms"] for r in rs]) if run in ("D", "E", "F", "G", "H") else "—"
                last_body = fmt_time([r["client"]["last_body_ms"] for r in rs]) if run in ("D", "E", "F", "G", "H") else "—"
            w(f"| {RUN_NAMES[run]} | {fmt_time(walls)} | {req[0]} / {req[1]} / {req[2]} | {split} | "
              f"{fmt_bytes(wire)} | {waves} | {last_tail} | {last_body} |")
        notes = []
        for run in ("E", "F", "G"):
            rs = rows.get((profile, project, run))
            if rs and d_bytes:
                b = med([received(r, run) for r in rs])
                q = med([sum(cell_requests(r, run)) for r in rs])
                notes.append(f"{run} against D: {fmt_bytes(d_bytes - b)} saved ({(d_bytes - b)/d_bytes:.0%}), "
                             f"{d_reqs - q:.0f} fewer requests")
        b_rows = rows.get((profile, project, "B"), [])
        b_bytes = med([received(r, "B") for r in b_rows]) if b_rows else None
        b_wall = med([r["wall_ms"] for r in b_rows]) if b_rows else None
        if BATCH and b_bytes:
            for run in ("E", "G", "H"):
                rs = rows.get((profile, project, run))
                if rs:
                    b = med([received(r, run) for r in rs])
                    wall = med([r["wall_ms"] for r in rs])
                    notes.append(f"{run} against B (same batch): {fmt_bytes(b_bytes - b)} fewer bytes ({(b_bytes - b)/b_bytes:.0%}), "
                                 f"wall time {wall/b_wall:.2f}× B's")
        a = rows.get((profile, project, "A"))
        if a:
            notes.append("A RestoreTask time (measured, from -clp:PerformanceSummary): " +
                         fmt_time([r["restore_task_ms"] for r in a if r["restore_task_ms"] is not None]))
        ar = rows.get((profile, project, "Aresolve"))
        if ar:
            notes.append("A resolution only, RestoreTask: " +
                         fmt_time([r["restore_task_ms"] for r in ar if r["restore_task_ms"] is not None]) +
                         f"; requests sent: {int(med([sum(cell_requests(r, 'A')) for r in ar]))}")
        for n in notes:
            w(f"- {n}")

# Fetch sets against the ground truth, from the first recorded iteration of each run.
w("\n### Fetched packages against the ground truth\n")
w("| Project | Run | Packages with bodies | Fetched, not used | Bytes of bodies not used | Used, not fetched | Extra tail requests | List entries | IDs at more than one version |")
w("| --- | --- | --- | --- | --- | --- | --- | --- | --- |")
for project in PROJECTS:
    for run in ["B", "Bpub", "C", "D", "E", "F", "G", "H"]:
        rs = rows.get(("none", project, run))
        if not rs:
            continue
        c = rs[0]["client"]
        unf = c["used_not_fetched"]
        w(f"| {project} | {run} | {c['bodies']} | {c['fetched_not_used']} | {fmt_bytes(c['fetched_not_used_bytes'])} | "
          f"{len(unf)}{' (' + ', '.join(unf) + ')' if unf else ''} | {c['tail_misses']} | "
          f"{c['list_versions'] if run == 'C' else '—'} | {c['ids_with_several_versions'] if run == 'C' else '—'} |")

w("\n### Tails that don't fit in 64 KiB\n")
w("| Set | Packages | Don't fit | Largest tail |")
w("| --- | --- | --- | --- |")
miss = [t for t in tails.values() if t["fits"] != "True"]
w(f"| All repacked packages | {len(tails)} | {len(miss)} | {fmt_bytes(max(int(t['tail']) for t in tails.values()))} |")
for project in PROJECTS:
    g = inputs[project]["ground"]
    gm = [t for t in g if tails[t]["fits"] != "True"]
    w(f"| {project}, packages restore selects | {len(g)} | {len(gm)}{' (' + ', '.join(gm) + ')' if gm else ''} | "
      f"{fmt_bytes(max(int(tails[t]['tail']) for t in g))} |")
w("\nNot fitting: " + ", ".join(f"{t['target']} ({fmt_bytes(int(t['tail']))})" for t in sorted(miss, key=lambda t: -int(t["tail"]))))

nug = os.path.join(scratch, "results", "nugetorg", "runs.jsonl")
if os.path.exists(nug) and not BATCH:
    w("\n### Against nuget.org, no shaping\n")
    w("| Project | Run | Wall time, median (min–max) | Runs | Bodies | Bytes received |")
    w("| --- | --- | --- | --- | --- | --- |")
    by = collections.defaultdict(list)
    for line in open(nug):
        r = json.loads(line)
        by[(r["project"], r["run"])].append(r)
    for project in PROJECTS:
        for run in ("A", "B"):
            rs = by.get((project, run), [])
            if not rs:
                continue
            bodies = rec = "—"
            if run == "B":
                cs = [json.load(open(os.path.join(scratch, "results", "nugetorg", f"nugetorg-{project}-B-{r['iter']}.json"))) for r in rs]
                errors += sum(c["error_count"] for c in cs)
                bodies = str(cs[0]["bodies"])
                rec = fmt_bytes(med([sum(c["bytes"].values()) for c in cs]))
            label = "A. Stock restore" if run == "A" else "B. From packages.sum, 8 plain GETs at a time, HTTP/1.1"
            w(f"| {project} | {label} | {fmt_time([r['wall_ms'] for r in rs])} | {len(rs)} (exits {sorted({r['exit'] for r in rs})}) | {bodies} | {rec} |")
    w(f"\nCheck errors including nuget.org runs: {errors}.")

with open(out_path, "w") as f:
    f.write("\n".join(out) + "\n")
print("\n".join(out))
