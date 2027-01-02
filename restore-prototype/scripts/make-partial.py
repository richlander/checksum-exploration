#!/usr/bin/env python3
"""Cuts a partial cache from a full one: keeps the packages whose rank, by sha256 of "<id> <version>", falls in
the first FRACTION. The rule depends only on the name, so every cache layout keeps the same packages.

usage: make-partial.py FULL_DIR OUT_DIR FRACTION
FULL_DIR holds <id>/<version>/ folders (NuGet's global packages folder and the prototype cache both do).
"""
import hashlib
import os
import shutil
import sys

full, out, fraction = sys.argv[1], sys.argv[2], float(sys.argv[3])
entries = sorted((i, v) for i in os.listdir(full) if not i.startswith(".") and os.path.isdir(os.path.join(full, i))
                 for v in os.listdir(os.path.join(full, i)))
rank = sorted(entries, key=lambda e: hashlib.sha256(f"{e[0]} {e[1]}".encode()).hexdigest())
keep = rank[: round(len(rank) * fraction)]
shutil.rmtree(out, ignore_errors=True)
for i, v in keep:
    shutil.copytree(os.path.join(full, i, v), os.path.join(out, i, v), symlinks=True)
print(f"{out}: kept {len(keep)} of {len(entries)}")
