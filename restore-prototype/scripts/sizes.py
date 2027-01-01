#!/usr/bin/env python3
"""Where the bytes are: selected and unused bytes by folder, and size-policy models.

usage: sizes.py FEED INPUTS_DIR PROJECT... > sizes.md

Reads each repacked archive's central directory (compressed sizes and offsets) and the
files the stock restore selected (INPUTS_DIR/<project>/files.json). Measured from the
archives; the policy rows model bytes and requests without a network.
"""
import json
import os
import re
import sys
import zipfile

feed, inputs, projects = sys.argv[1], sys.argv[2], sys.argv[3:]
TAIL = 64 * 1024
# RIDs that a linux-x64 app uses from runtimes/, in the RID graph that .NET 8 and later ship.
LINUX_X64 = {"linux-x64", "linux", "unix", "any"}
BUILD_REF = re.compile(r'''(?:MSBuildThisFileDirectory\)[^"<]*?|\.\.[\\/])(tools|lib|content|runtimes|native|bin|tasks)(?=[\\/"';<)]|$)''', re.I)
GAP = 1024


def category(name):
    parts = name.split("/")
    top = parts[0]
    if top in ("lib", "ref") and len(parts) > 2:
        return f"{top}/<tfm>"
    if top == "runtimes" and len(parts) > 2:
        return "runtimes/<rid>"
    if top in ("build", "buildTransitive", "buildMultiTargeting", "analyzers", "tools", "content", "contentFiles"):
        return top
    return "other" if "/" in name else "root files"


def layout(target):
    pid, ver = target.split(" ")
    path = os.path.join(feed, f"{pid}.{ver}.nupkg")
    size = os.path.getsize(path)
    with zipfile.ZipFile(path) as z:
        infos = sorted(z.infolist(), key=lambda i: i.header_offset)
    with open(path, "rb") as f:
        f.seek(-22, 2)
        end = f.read(22)
    cd = int.from_bytes(end[16:20], "little")
    spans = []
    for i, info in enumerate(infos):
        stop = infos[i + 1].header_offset if i + 1 < len(infos) else cd
        spans.append((info.filename, info.header_offset, stop))
    return size, cd, spans


def fmt(b):
    for unit, s in (("GB", 1e9), ("MB", 1e6), ("KB", 1e3)):
        if b >= s:
            return f"{b/s:.1f} {unit}"
    return f"{b} B"


def plan(size, spans, chosen, whole, remainder, fraction, tail_first=True):
    """Returns (requests, bytes, waves) to fetch the selected files of one package."""
    if not tail_first and size <= whole:
        return 1, size, 1
    start = max(0, size - TAIL)
    reqs, got, waves = 1, size - start, 1
    tail_start = min([start] + [s[1] for s in spans if s[0].endswith(".nuspec") and "/" not in s[0]])
    if tail_start < start:
        reqs, got, waves = 2, got + (start - tail_start), 2
        start = tail_start
    segs = []
    for name, off, stop in spans:
        if name not in chosen:
            continue
        stop = min(stop, start)
        if off >= stop:
            continue
        if segs and off - segs[-1][1] <= GAP:
            segs[-1][1] = max(segs[-1][1], stop)
        else:
            segs.append([off, stop])
    if start == 0 or not chosen:
        return reqs, got, waves
    selected = sum(b - a for a, b in segs)
    if remainder is not None and (start <= remainder or selected >= fraction * start):
        return reqs + 1, got + start, waves + 1
    if not segs:
        return reqs, got, waves
    return reqs + len(segs), got + selected, waves + 1


out = []
w = out.append
for project in projects:
    files = json.load(open(os.path.join(inputs, project, "files.json")))
    ground = [l for l in open(os.path.join(inputs, project, "ground.txt")).read().split("\n") if l]
    cats = {}
    per = []
    layouts = {}
    for t in ground:
        size, cd, spans = layout(t)
        layouts[t] = (size, spans)
        chosen = set(files.get(t, []))
        used = unused = 0
        for name, off, stop in spans:
            c = cats.setdefault(category(name), [0, 0])
            if name in chosen:
                c[0] += stop - off
                used += stop - off
            else:
                c[1] += stop - off
                unused += stop - off
        per.append((t, size, used, unused))
    total = sum(p[1] for p in per)
    used_total = sum(p[2] for p in per)
    w(f"\n#### {project}: {len(ground)} packages, {fmt(total)} of archives, {fmt(used_total)} "
      f"({used_total/total:.0%}) in files the restore selects\n")
    w("| Folder | Selected bytes | Unused bytes |")
    w("| --- | --- | --- |")
    for c, (u, n) in sorted(cats.items(), key=lambda kv: -kv[1][1]):
        w(f"| `{c}` | {fmt(u)} | {fmt(n)} |")
    rid_used = 0
    for t in ground:
        _, spans = layouts[t]
        chosen = set(files.get(t, []))
        for name, off, stop in spans:
            parts = name.split("/")
            if name in chosen and not (parts[0] == "runtimes" and len(parts) > 2 and parts[1] not in LINUX_X64):
                rid_used += stop - off
    w(f"\nWith `RuntimeIdentifier=linux-x64` (modeled by keeping only `runtimes/` folders for linux-x64, linux, unix and any): "
      f"{fmt(rid_used)} ({rid_used/total:.0%}) selected.\n")
    # Build files that the restore selects can point back into folders it doesn't select, such as
    # a targets file that runs a tool from tools/. The assets file doesn't list those files.
    refs = []
    for t in ground:
        _, spans = layouts[t]
        chosen = set(files.get(t, []))
        build = [n for n in chosen if n.split("/")[0] in ("build", "buildTransitive", "buildMultiTargeting")
                 and n.lower().endswith((".props", ".targets"))]
        if not build:
            continue
        pid, ver = t.split(" ")
        # Selected build files can import others in the package, so scan every build file.
        build_dirs = {"build", "buildtransitive", "buildmultitargeting"}
        with zipfile.ZipFile(os.path.join(feed, f"{pid}.{ver}.nupkg")) as z:
            folders = set()
            for n in z.namelist():
                if n.split("/")[0].lower() in build_dirs and n.lower().endswith((".props", ".targets")):
                    folders.update(m.group(1).lower() for m in BUILD_REF.finditer(z.read(n).decode("utf-8", "replace")))
        extra = sum(stop - off for name, off, stop in spans if name not in chosen
                    and (name.split("/")[0].lower() in folders or name.split("/")[0].lower() in build_dirs))
        if extra:
            refs.append((t, sorted(folders) + ["other build files"], extra))
    if refs:
        w(f"Selected build files refer into unselected folders in {len(refs)} packages, holding {fmt(sum(r[2] for r in refs))} "
          f"(an upper bound on what E, G and H could miss): " +
          ", ".join(f"{t} (`{'`, `'.join(f)}` {fmt(x)})" for t, f, x in sorted(refs, key=lambda r: -r[2])) + "\n")
    else:
        w("No selected build file refers into an unselected folder.\n")
    w("\nPackages with the most unused bytes:\n")
    w("| Package | Archive | Selected | Unused | Where the unused bytes are |")
    w("| --- | --- | --- | --- | --- |")
    for t, size, used, unused in sorted(per, key=lambda p: -p[3])[:8]:
        _, spans = layouts[t]
        chosen = set(files.get(t, []))
        where = {}
        for name, off, stop in spans:
            if name not in chosen:
                key = "/".join(name.split("/")[:2]) if "/" in name else name
                where[key] = where.get(key, 0) + stop - off
        top = sorted(where.items(), key=lambda kv: -kv[1])[:4]
        w(f"| {t} | {fmt(size)} | {fmt(used)} | {fmt(unused)} | "
          + ", ".join(f"`{k}` {fmt(v)}" for k, v in top) + f"{', …' if len(where) > 4 else ''} ({len(where)} folders) |")
    w("\nModeled fetch policies for the packages restore selects (no network; bytes and requests only):\n")
    w("| Policy | Requests | Bytes | Longest chain per package |")
    w("| --- | --- | --- | --- |")
    policies = [
        ("Whole archives (B)", dict(whole=1 << 62, remainder=None, fraction=0, tail_first=False)),
        ("Tail, then the rest (D)", dict(whole=0, remainder=1 << 62, fraction=0)),
        ("Tail, then selected files (E)", dict(whole=0, remainder=None, fraction=2)),
    ]
    for whole in (256 << 10, 1 << 20):
        for rem in (256 << 10, 1 << 20):
            for frac in (0.5, 0.75):
                policies.append((f"Whole if ≤ {fmt(whole)}; else tail, then the rest if ≤ {fmt(rem)} or ≥ {frac:.0%} used, else ranges",
                                 dict(whole=whole, remainder=rem, fraction=frac, tail_first=False)))
    for label, kw in policies:
        r = b = chain = 0
        for t in ground:
            size, spans = layouts[t]
            q, got, waves = plan(size, spans, set(files.get(t, [])), **kw)
            r, b, chain = r + q, b + got, max(chain, waves)
        w(f"| {label} | {r} | {fmt(b)} | {chain} |")
print("\n".join(out))
