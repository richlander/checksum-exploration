#!/usr/bin/env python3
"""Tables for the next round (experiments 1 to 4), in Markdown.

usage: analyze-next.py RESULTS_DIR > tables.md
RESULTS_DIR holds first-<profile>/, common-<profile>/ and nugetorg-first/ from run-first.sh, run-common.sh and
nugetorg-first.sh, and the phase 1 <profile>/runs.jsonl for stock run A.
Every figure here is measured. Medians over iterations, with the range in brackets.
"""
import glob
import json
import os
import re
import statistics
import sys
from collections import defaultdict

root = sys.argv[1]
PROFILES = ["none", "rtt1-1gbit", "rtt20-1gbit", "rtt20-100mbit", "rtt100-20mbit"]
PROJECTS = ["small", "medium", "large"]


def med(xs):
    return statistics.median(xs) if xs else None


def sec(xs):
    if not xs:
        return "–"
    return f"{med(xs) / 1000:.2f} s [{min(xs) / 1000:.2f}–{max(xs) / 1000:.2f}]"


def mb(x):
    return f"{x / 1e6:.1f}"


def jsonl(path):
    return [json.loads(l) for l in open(path)] if os.path.exists(path) else []


def stock_a(profile, project):
    return [r["wall_ms"] for r in jsonl(f"{root}/{profile}/runs.jsonl")
            if r["project"] == project and r["run"] == "A" and r["exit"] == 0 and r["iter"] > 0]


def perf(log):
    """RestoreTask ms and summed evaluation ms from a stock restore log with -clp:PerformanceSummary."""
    text = open(log).read() if os.path.exists(log) else ""
    task = re.search(r"^\s*(\d+) ms\s+RestoreTask\s", text, re.M)
    ev = 0
    m = re.search(r"Project Evaluation Performance Summary:\n((?:\s+\d+ ms .*\n)+)", text)
    if m:
        ev = sum(int(x) for x in re.findall(r"^\s+(\d+) ms", m.group(1), re.M))
    return (int(task.group(1)) if task else None), ev


# Experiments 1 and 2
CONFIGS = ["tails-whole", "tails-selected", "union-selected", "framework-selected", "direct-selected"]
print("## Experiments 1 and 2: first restore with NuGet's resolver\n")
checks = defaultdict(int)
for profile in PROFILES:
    d = f"{root}/first-{profile}"
    runs = jsonl(f"{d}/runs.jsonl")
    if not runs:
        continue
    print(f"### {profile}\n")
    print("| Project | Run | Wall | Requests (versions / records / tails / bodies) | MB received | Waves | "
          "Last tail | Last body | Tails dropped |")
    print("| --- | --- | --- | --- | --- | --- | --- | --- | --- |")
    for p in PROJECTS:
        a = stock_a(profile, p)
        if a:
            print(f"| {p} | stock A (phase 1) | {sec(a)} | | | | | | |")
        for c in CONFIGS:
            rs = [r for r in runs if r["project"] == p and r["config"] == c]
            if not rs:
                continue
            checks["runs"] += len(rs)
            checks["nonzero exit"] += sum(r["exit"] != 0 for r in rs)
            res = [json.load(open(f)) for f in sorted(glob.glob(f"{d}/{profile}-{p}-{c}-*.json"))]
            for x in res:
                checks["errors"] += len(x["errors"])
                checks["used not resolved"] += len(x.get("used_not_resolved", []))
                checks["resolved not used"] += len(x.get("resolved_not_used", []))
                checks["selection differs"] += len(x.get("selected_not_in_ground", [])) + len(x.get("ground_not_selected", []))
            x = res[0]
            req = x["requests"]
            reqs = " / ".join(str(req.get(k, 0)) for k in ["versions", "record", "tail", "body"])
            print(f"| {p} | {c} | {sec([r['wall_ms'] for r in rs])} | {reqs} | {mb(sum(x['bytes'].values()))} | "
                  f"{x['waves']} | {sec([y['last_tail_ms'] for y in res])} | {sec([y['last_body_ms'] for y in res])} | "
                  f"{x['tails_not_resolved']} of {x['tails']} |")
    print()
print("Checks over every run: " + ", ".join(f"{k} {v}" for k, v in checks.items()) + "\n")

# Experiment 3
print("## Experiment 3: the common cases\n")
checks = defaultdict(int)
for profile in PROFILES:
    d = f"{root}/common-{profile}"
    runs = jsonl(f"{d}/runs.jsonl")
    if not runs:
        continue
    print(f"### {profile}\n")
    print("| Project | Case | Run | Wall | Requests | MB received |")
    print("| --- | --- | --- | --- | --- | --- |")
    for p in ["medium", "large"]:
        for case in ["add", "bump", "c50", "c90", "noop"]:
            for kind in ["A", "W", "S", "B", "H", "N"]:
                r = f"{kind}-{case}"
                rs = [x for x in runs if x["project"] == p and x["run"] == r]
                if not rs:
                    continue
                checks["runs"] += len(rs)
                checks["nonzero exit"] += sum(x["exit"] != 0 for x in rs)
                files = sorted(glob.glob(f"{d}/{profile}-{p}-{r}-*.json"))
                reqs = byts = ""
                if files:
                    res = [json.load(open(f)) for f in files]
                    for y in res:
                        checks["errors"] += len(y.get("errors", []))
                        checks["used not fetched"] += len(y.get("used_not_fetched", []) or [])
                    y = res[0]
                    if "requests" in y:
                        reqs = str(sum(y["requests"].values()))
                        byts = mb(sum(y["bytes"].values()))
                    elif kind == "N":
                        reqs = "1"
                else:
                    # Stock: bytes from the loopback counter, which counts both directions.
                    byts = f"{mb(med([x['lo_bytes'] for x in rs]))} (loopback, both ways)"
                name = {"A": "stock", "W": "FirstRestore, whole", "S": "FirstRestore, selected",
                        "B": "packages.sum, whole", "H": "packages.sum, size policy", "N": "hash packages.sum + 1 record"}[kind]
                print(f"| {p} | {case} | {name} | {sec([x['wall_ms'] for x in rs])} | {reqs} | {byts} |")
        # The no-op split: stock wall minus RestoreTask is CLI startup and evaluation.
        logs = sorted(glob.glob(f"{d}/{profile}-{p}-A-noop-*.log"))
        logs = [l for l in logs if not l.endswith(".prep.log")]
        walls = {x["iter"]: x["wall_ms"] for x in runs if x["project"] == p and x["run"] == "A-noop"}
        split = []
        for l in logs:
            it = int(re.search(r"-(\d+)\.log$", l).group(1))
            task, ev = perf(l)
            if task is not None and it in walls:
                split.append((walls[it], task, ev))
        if split:
            print(f"| {p} | noop split | stock: RestoreTask | {sec([s[1] for s in split])} | | |")
            print(f"| {p} | noop split | stock: wall − RestoreTask (CLI startup, evaluation) | "
                  f"{sec([s[0] - s[1] for s in split])} | | |")
            print(f"| {p} | noop split | stock: evaluation, summed over projects | {sec([s[2] for s in split])} | | |")
    print()
print("Checks over every run: " + ", ".join(f"{k} {v}" for k, v in checks.items()) + "\n")

# Experiment 4
d = f"{root}/nugetorg-first"
runs = jsonl(f"{d}/runs.jsonl")
if runs:
    print("## Experiment 4: published packages on nuget.org\n")
    order = ["A"] + [f"{k}-{n}" for k in ["B", "B2", "W", "W2", "S", "S2"] for n in (8, 16, 32)]
    order = [r for r in order if any(x["run"] == r for x in runs)]
    # One row per run, since there are many: B, W and S over HTTP/1.1; B2, W2 and S2 over HTTP/2.
    print("| Run | " + " | ".join(PROJECTS) + " |")
    print("| --- |" + " --- |" * len(PROJECTS))
    for r in order:
        cells = [sec([x["wall_ms"] for x in runs if x["project"] == p and x["run"] == r and x["exit"] == 0]) for p in PROJECTS]
        print(f"| {r} | " + " | ".join(cells) + " |")
    throttled = errors = mism = 0
    versions = defaultdict(int)
    for f in glob.glob(f"{d}/nugetorg-*-[WS]-*.json") + glob.glob(f"{d}/nugetorg-*-[WS]2-*.json"):
        y = json.load(open(f))
        throttled += y["throttled"]
        errors += len(y["errors"])
        mism += len(y["used_not_resolved"]) + len(y["resolved_not_used"]) + len(y.get("selected_not_in_ground", [])) + \
            len(y.get("ground_not_selected", []))
        for k, v in y["http_versions"].items():
            versions[k] += v
    print(f"\nRuns: {len(runs)}, nonzero exit {sum(x['exit'] != 0 for x in runs)}. Prototype runs: 429/503 retries "
          f"{throttled}, errors {errors}, set or selection mismatches {mism}, HTTP versions {dict(versions)}.\n")
