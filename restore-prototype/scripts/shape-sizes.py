#!/usr/bin/env python3
"""What each dependencies.sum shape adds to the tail: the size of dependencies.sum, and the bytes from the
nuspec's local header to the end of the archive (the tail a client needs), against the 64 KiB request.

usage: shape-sizes.py NAME=FEED_DIR [NAME=FEED_DIR ...]
"""
import os
import statistics
import sys
import zipfile

print("| Shape | Packages | dependencies.sum uncompressed, median | p90 | max | total | Tail needed (compressed, nuspec to end), median | p90 | Over 64 KiB |")
print("| --- | --- | --- | --- | --- | --- | --- | --- | --- |")
for arg in sys.argv[1:]:
    name, feed = arg.split("=", 1)
    deps, tails = [], []
    for f in sorted(os.listdir(feed)):
        path = os.path.join(feed, f)
        with zipfile.ZipFile(path) as z:
            infos = z.infolist()
            nuspec = infos[-3]
            assert nuspec.filename.endswith(".nuspec") and infos[-2].filename == "dependencies.sum", f
            deps.append(infos[-2].file_size)
            tails.append(os.path.getsize(path) - nuspec.header_offset)
    q = lambda xs, p: sorted(xs)[int(p * (len(xs) - 1))]
    kib = lambda x: f"{x / 1024:.1f} KiB"
    print(f"| {name} | {len(deps)} | {kib(statistics.median(deps))} | {kib(q(deps, .9))} | {kib(max(deps))} | "
          f"{sum(deps) / 1e6:.1f} MB | {kib(statistics.median(tails))} | {kib(q(tails, .9))} | {sum(t > 65536 for t in tails)} |")
