#!/usr/bin/env python3
"""Write the prototype's inputs for one project.

usage: prepare-inputs.py GROUND_DIR LOG_SUM PUBLISHED_FLAT OUT_DIR

OUT_DIR/packages.sum            repacked archives: size, sha512, files.sum sha512
OUT_DIR/packages.published.sum  published archives, with files.sum generated from the archive
OUT_DIR/direct.txt              direct references at their lower bounds, plus implicit packages
OUT_DIR/ground.txt              packages the stock restore selected, plus implicit packages
OUT_DIR/files.json              files the stock restore selected from each package
"""
import hashlib
import json
import os
import sys
import zipfile

HEADER = "# nuget-checksum/v1\n"


def read_sum(path):
    facts = {}
    text = open(path, encoding="utf-8").read()
    assert text.startswith(HEADER)
    for line in text[len(HEADER):].splitlines():
        subject, _, fact = line.rpartition(" ")
        kind, _, value = fact.partition(":")
        facts.setdefault(subject, {})[kind] = value
    return facts


def generated_files_sum(target, archive):
    entries = {}
    with zipfile.ZipFile(archive) as z:
        for info in z.infolist():
            if info.filename.endswith("/"):
                continue
            data = z.read(info)
            if info.filename in entries:
                assert entries[info.filename] == data, f"conflicting repeat {target}/{info.filename}"
                continue
            entries[info.filename] = data
    out = [HEADER]
    for name in sorted((n for n in entries if n != "files.sum"), key=lambda n: n.encode("utf-8")):
        d = entries[name]
        out.append(f"{target}/{name} size:{len(d)}\n")
        out.append(f"{target}/{name} sha3-512:{hashlib.sha3_512(d).hexdigest()}\n")
        out.append(f"{target}/{name} sha512:{hashlib.sha512(d).hexdigest()}\n")
    return "".join(out).encode("utf-8")


def main(ground_dir, log_sum, flat, out):
    g = json.load(open(os.path.join(ground_dir, "ground.json")))
    log = read_sum(log_sum)
    os.makedirs(out, exist_ok=True)
    wanted = sorted(set(g["packages"]) | set(g["implicit"]))
    repacked, published = [HEADER], [HEADER]
    for t in wanted:
        f = log[t + "/files.sum"]
        repacked.append(f"{t} size:{log[t]['size']}\n{t} sha512:{log[t]['sha512']}\n{t}/files.sum sha512:{f['sha512']}\n")
        pid, ver = t.split(" ")
        archive = os.path.join(flat, pid, ver, f"{pid}.{ver}.nupkg")
        data = open(archive, "rb").read()
        fs = generated_files_sum(t, archive)
        published.append(f"{t} size:{len(data)}\n{t} sha512:{hashlib.sha512(data).hexdigest()}\n"
                         f"{t}/files.sum sha512:{hashlib.sha512(fs).hexdigest()}\n")
    open(os.path.join(out, "packages.sum"), "w", encoding="utf-8", newline="\n").write("".join(repacked))
    open(os.path.join(out, "packages.published.sum"), "w", encoding="utf-8", newline="\n").write("".join(published))
    open(os.path.join(out, "direct.txt"), "w").write("\n".join(sorted(set(g["direct"]) | set(g["implicit"]))) + "\n")
    open(os.path.join(out, "ground.txt"), "w").write("\n".join(wanted) + "\n")
    json.dump(g["files"], open(os.path.join(out, "files.json"), "w"), indent=0, sort_keys=True)
    print(f"{out}: {len(wanted)} packages, {len(set(g['direct']))} direct")


if __name__ == "__main__":
    main(*sys.argv[1:])
