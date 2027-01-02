#!/usr/bin/env python3
"""Write modeled log records for a repacked feed.

usage: make-log.py FEED_DIR SUMS_DIR OUT_DIR

FEED_DIR holds <id>.<version>.nupkg, SUMS_DIR/packages/<id>/<version>/files.sum the checksum files.
Writes OUT_DIR/records/<id>/<version>.txt: the size and digests of the archive and the size, line count
and digests of files.sum, in nuget-checksum/v1 lines, as a log record would carry them.
"""
import hashlib
import os
import sys
from concurrent.futures import ThreadPoolExecutor

feed, sums, out = sys.argv[1:4]


def one(folder):
    target = folder.replace(os.sep, " ")
    pid, ver = target.split(" ")
    files_sum = open(os.path.join(sums, "packages", folder, "files.sum"), "rb").read()
    archive = open(os.path.join(feed, f"{pid}.{ver}.nupkg"), "rb").read()
    lines = [
        "# nuget-checksum/v1",
        f"{target} size:{len(archive)}",
        f"{target} sha3-512:{hashlib.sha3_512(archive).hexdigest()}",
        f"{target} sha512:{hashlib.sha512(archive).hexdigest()}",
        f"{target}/files.sum lines:{files_sum.count(b'\n')}",
        f"{target}/files.sum sha3-512:{hashlib.sha3_512(files_sum).hexdigest()}",
        f"{target}/files.sum sha512:{hashlib.sha512(files_sum).hexdigest()}",
        f"{target}/files.sum size:{len(files_sum)}",
    ]
    path = os.path.join(out, "records", pid, ver + ".txt")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


folders = [os.path.join(i, v) for i in sorted(os.listdir(os.path.join(sums, "packages")))
           for v in sorted(os.listdir(os.path.join(sums, "packages", i)))]
with ThreadPoolExecutor(8) as pool:
    list(pool.map(one, folders))
print(f"{len(folders)} records in {out}/records")
