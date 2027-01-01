#!/usr/bin/env python3
"""Extract the ground truth of a stock restore.

usage: ground.py GROUND_DIR

Reads GROUND_DIR/assets/**/project.assets.json and GROUND_DIR/http (the stock
client's HTTP cache). Writes GROUND_DIR/ground.json.
"""
import glob
import io
import json
import os
import re
import sys
import zipfile
import xml.etree.ElementTree as ET

ASSET_KEYS = ["compile", "runtime", "resource", "native", "build", "buildMultiTargeting",
              "contentFiles", "runtimeTargets", "embed"]


def lower_bound(range_text):
    m = re.match(r"^\s*([\[\(]?)\s*([^,\]\)\s]*)", range_text)
    inclusive, version = m.group(1) != "(", m.group(2)
    return version if version and inclusive else None


def normalize(version):
    # Assets keys and nuspecs may carry build metadata or four parts. NuGet normalizes
    # by dropping metadata and a zero fourth part.
    v = version.split("+")[0]
    core, _, pre = v.partition("-")
    parts = core.split(".")
    while len(parts) < 3:
        parts.append("0")
    if len(parts) == 4 and parts[3] == "0":
        parts = parts[:3]
    parts = [str(int(x)) for x in parts]
    return ".".join(parts) + ("-" + pre if pre else "")


def key(pid, version):
    return f"{pid.lower()} {normalize(version).lower()}"


def main(ground):
    packages, implicit, direct, pinned = set(), set(), set(), set()
    files = {}
    edges = {}
    roots = set()
    for path in sorted(glob.glob(os.path.join(ground, "assets", "**", "project.assets.json"), recursive=True)):
        with open(path, encoding="utf-8") as f:
            assets = json.load(f)
        libs = assets["libraries"]
        for name, lib in libs.items():
            if lib["type"] == "package":
                pid, ver = name.split("/")
                packages.add(key(pid, ver))
        for fw in assets["project"]["frameworks"].values():
            for pid, dep in fw.get("dependencies", {}).items():
                if dep.get("target") == "Package":
                    lb = lower_bound(dep.get("version", ""))
                    if lb:
                        direct.add(key(pid, lb))
            for pid, ver in fw.get("centralPackageVersions", {}).items():
                lb = lower_bound(ver)
                if lb:
                    pinned.add(key(pid, lb))
            for d in fw.get("downloadDependencies", []):
                for v in d["version"].strip("[]").split(","):
                    implicit.add(key(d["name"], v.strip()))
        for target_name, target in assets["targets"].items():
            selected = {n.split("/")[0].lower(): n.split("/")[1] for n, v in target.items() if v.get("type") == "package"}
            for name, entry in target.items():
                if entry.get("type") != "package":
                    continue
                pid, ver = name.split("/")
                k = key(pid, ver)
                chosen = files.setdefault(k, set())
                for asset_key in ASSET_KEYS:
                    for p, props in entry.get(asset_key, {}).items():
                        if p.endswith("_._"):
                            continue
                        chosen.add(p)
                        for ext in (props or {}).get("related", "").split(";"):
                            if ext:
                                chosen.add(p[: p.rfind(".")] + ext)
                lib = libs[name]
                chosen.update(p for p in lib.get("files", []) if p.startswith("analyzers/"))
                for dep_id in entry.get("dependencies", {}):
                    if dep_id.lower() in selected:
                        edges.setdefault((target_name, k), set()).add(
                            (target_name, key(dep_id, selected[dep_id.lower()])))
            # Project roots for this target: packages the project names directly.
            for fw_name, fw in assets["project"]["frameworks"].items():
                for pid, dep in fw.get("dependencies", {}).items():
                    if dep.get("target") == "Package" and pid.lower() in selected:
                        roots.add((target_name, key(pid, selected[pid.lower()])))

    # Longest chain of packages from a project, for estimating the stock walk's waves.
    memo = {}

    def depth(node, stack=()):
        if node in memo:
            return memo[node]
        if node in stack:
            return 0
        d = 1 + max((depth(c, stack + (node,)) for c in edges.get(node, ())), default=0)
        memo[node] = d
        return d

    graph_depth = max((depth(r) for r in roots), default=0)

    walk, lists = set(), set()
    for f in glob.glob(os.path.join(ground, "http", "*", "*")):
        base = os.path.basename(f)
        if base.startswith("list_"):
            lists.add(base[len("list_"):-len(".dat")])
        elif base.startswith("nupkg_"):
            with zipfile.ZipFile(f) as z:
                spec = next(n for n in z.namelist() if "/" not in n and n.lower().endswith(".nuspec"))
                meta = ET.fromstring(z.read(spec)).find("{*}metadata")
                walk.add(key(meta.find("{*}id").text, meta.find("{*}version").text))

    result = {
        "sdk": open(os.path.join(ground, "sdk.txt")).read().strip(),
        "packages": sorted(packages),
        "implicit": sorted(implicit - packages),
        "direct": sorted(direct),
        "pinned": sorted(pinned),
        "graph_depth": graph_depth,
        "walk_archives": sorted(walk),
        "walk_unused_archives": sorted(walk - packages - implicit),
        "version_lists": sorted(lists),
        "files": {k: sorted(v) for k, v in sorted(files.items())},
    }
    with open(os.path.join(ground, "ground.json"), "w", encoding="utf-8") as f:
        json.dump(result, f, indent=1)
    print(f"{ground}: packages={len(packages)} implicit={len(result['implicit'])} direct={len(direct)} "
          f"pinned={len(pinned)} depth={graph_depth} walk_archives={len(walk)} "
          f"unused={len(result['walk_unused_archives'])} lists={len(lists)}")


if __name__ == "__main__":
    main(sys.argv[1])
