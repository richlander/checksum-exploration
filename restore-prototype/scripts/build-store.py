#!/usr/bin/env python3
"""Assemble the published feed from the stock client's HTTP caches.

usage: build-store.py STORE GROUND_DIR...

The version lists and archives are the exact responses nuget.org gave the
ground-truth restores, so the stock client walks the same graph locally.
"""
import glob
import json
import os
import shutil
import sys
import zipfile
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(__file__))
from ground import key  # noqa: E402

store, grounds = sys.argv[1], sys.argv[2:]
lists_dir = os.path.join(store, "published", "lists")
flat = os.path.join(store, "published", "flat")
os.makedirs(lists_dir, exist_ok=True)
archives = conflicts = 0
for ground in grounds:
    for f in glob.glob(os.path.join(ground, "http", "*", "*")):
        base = os.path.basename(f)
        if base.startswith("list_"):
            pid = base[len("list_"):-len(".dat")]
            dest = os.path.join(lists_dir, pid + ".json")
            if os.path.exists(dest):
                old = json.load(open(dest))["versions"]
                new = json.load(open(f))["versions"]
                if old != new:
                    conflicts += 1
                    if len(new) <= len(old):
                        continue
            shutil.copyfile(f, dest)
        elif base.startswith("nupkg_"):
            with zipfile.ZipFile(f) as z:
                spec = next(n for n in z.namelist() if "/" not in n and n.lower().endswith(".nuspec"))
                meta = ET.fromstring(z.read(spec)).find("{*}metadata")
                pid, ver = key(meta.find("{*}id").text, meta.find("{*}version").text).split(" ")
            d = os.path.join(flat, pid, ver)
            dest = os.path.join(d, f"{pid}.{ver}.nupkg")
            if not os.path.exists(dest):
                os.makedirs(d, exist_ok=True)
                shutil.copyfile(f, dest)
                archives += 1
print(f"published: {archives} archives, {len(os.listdir(lists_dir))} version lists, {conflicts} list conflicts")
