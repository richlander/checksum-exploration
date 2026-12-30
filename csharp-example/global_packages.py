"""Check detached lists against NuGet's global packages folder on Linux."""
from pathlib import Path
import subprocess

CONVERT = r's|^[^ ]+ [^/]+/(.*) sha512:([0-9a-f]+)$|\2  \1|p'


def path_key(path):
    # bytes.lower changes only ASCII A-Z. Never apply Unicode folding to the path.
    return path.encode("utf-8").lower()


def path_index(paths):
    index = {}
    for path in paths:
        other = index.setdefault(path_key(path), path)
        if other != path:
            raise ValueError(f"ASCII case collision: {other!r} and {path!r}")
    return index


def read_entries(manifest, target):
    """Read the three facts and retain their line numbers for the worked example."""
    entries = {}
    raw = manifest.read_bytes()
    if b"\r" in raw or not raw.endswith(b"\n"):
        raise ValueError(f"Invalid line endings in {manifest}")
    lines = raw.decode("utf-8").split("\n")[:-1]
    if lines[:1] != ["# nuget-checksum/v1"]:
        raise ValueError(manifest)
    for number, line in enumerate(lines[1:], 2):
        owner, fact = line.rsplit(" ", 1)
        package, sep, path = owner.partition("/")
        if package != target or not sep or not path:
            raise ValueError(owner)
        key, value = fact.split(":", 1)
        facts = entries.setdefault(path, {})
        if key in facts:
            raise ValueError(f"Duplicate {key} for {path!r}")
        facts[key] = number, value
    ordered = [(path, key) for path in sorted(entries) for key in ("size", "sha3-512", "sha512")]
    if any(entries[path].get(key, (None,))[0] != i for i, (path, key) in enumerate(ordered, 2)) or len(lines) != 1 + len(ordered):
        raise ValueError(f"Unsorted or incomplete file list in {manifest}")
    return entries


def check_folder(manifest, target, folder):
    if not folder.is_dir():
        raise FileNotFoundError(folder)
    entries = read_entries(manifest, target)
    listed = path_index(entries)
    found = {}
    extras = []
    for file in folder.rglob("*"):
        if not file.is_file():
            continue
        stored = file.relative_to(folder).as_posix()
        path = listed.get(path_key(stored))
        if path is None:
            extras.append(stored)
        elif path in found:
            raise ValueError(f"More than one local file for {path!r}")
        else:
            found[path] = stored

    # Run the ordinary exact-name conversion unchanged, including absent paths.
    converted = subprocess.check_output(["sed", "-nE", CONVERT, manifest])
    expected = "".join(f"{f['sha512'][1]}  {p}\n" for p, f in entries.items())
    if converted != expected.encode():
        raise ValueError("The sed conversion did not cover every SHA-512 line")
    raw = subprocess.run(["sha512sum", "-c"], input=converted, cwd=folder, capture_output=True)
    exact_count = sum(path == actual for path, actual in found.items())
    if (raw.returncode != int(exact_count < len(entries))
            or raw.stdout.count(b": OK\n") != exact_count):
        raise RuntimeError(f"Unexpected exact-name results for {target}: {raw.stderr.decode()}")

    # Use the actual on-disk spelling only in the checker's input.
    checks = []
    rows = []
    for path, facts in entries.items():
        stored = found.get(path)
        first, last = facts["size"][0], facts["sha512"][0]
        rows.append((f"{first}–{last}", path, stored))
        if stored is None:
            continue
        file = folder / stored
        if file.stat().st_size != int(facts["size"][1]):
            raise ValueError(f"Size mismatch: {file}")
        digest = subprocess.check_output(["openssl", "dgst", "-sha3-512", "-binary", file])
        if digest.hex() != facts["sha3-512"][1]:
            raise ValueError(f"SHA3-512 mismatch: {file}")
        checks.append(f"{facts['sha512'][1]}  {stored}\n")
    if checks:
        subprocess.run(["sha512sum", "-c"], cwd=folder, input="".join(checks).encode(),
                       stdout=subprocess.PIPE, check=True)
    return rows, sorted(extras), raw.returncode


def worked_example(work, cache, targets):
    sections = ["## Global packages folder",
                "These checks ran on a case-sensitive Linux file system. "
                "The lists came from the published archives. The compared files came from "
                "the global packages folder reported by `dotnet nuget locals global-packages --list`. "
                "The SDK restored into a temporary global packages folder, using today’s layout. Compare the proposed "
                "[cache layout](#cache-layout).",
                "Run this command from the repository root to check the recorded names exactly.",
                "```sh\n" + r"""cache=$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')
for package in newtonsoft.json/13.0.3 system.text.json/9.0.1; do
    list="$PWD/csharp-example/packages/$package/files.sum"
    (cd "$cache/$package" && sed -nE '""" + CONVERT + """' "$list" | sha512sum -c)
done
```""",
                "The [verification code](csharp-example/global_packages.py) then looks up each "
                "stored path using the ASCII rule and passes the matching on-disk names to "
                "`sha512sum -c`. It also checks byte counts and SHA3-512 with OpenSSL. "
                "Each row below covers all three lines in the linked `files.sum`, counting its header as line 1."]
    for target, title in targets:
        path = Path(*target.split())
        relative = Path("packages") / path / "files.sum"
        rows, extras, status = check_folder(work / relative, target, cache / path)
        exact = [row for row in rows if row[1] == row[2]]
        changed = [row for row in rows if row[2] is not None and row[1] != row[2]]
        absent = [row for row in rows if row[2] is None]
        sections.extend([
            f"### {title}",
            f"Of {len(rows)} paths in [`files.sum`](csharp-example/{relative}), "
            f"{len(exact)} passed with their recorded names, {len(changed)} passed after "
            f"an ASCII case match and {len(absent)} were absent. "
            f"The exact-name command reported {len(changed) + len(absent)} unreadable paths "
            f"and exited with status {status}. "
            f"All {len(exact) + len(changed)} files found passed the size and both digest checks.",
            "| Lines | Recorded path | Result |\n|---|---|---|\n" +
            "\n".join(f"| {n} | `{p}` | " +
                      ("Absent" if actual is None else f"Passed as `{actual}`") + " |"
                      for n, p, actual in changed + absent),
            "Today’s client also keeps " + ", ".join(f"`{p}`" for p in extras) +
            " in the package directory. They are unlisted, so a reader does not use them as "
            "package content. In the proposed cache layout, a package directory holds only "
            "content from the package.",
            f"<details>\n<summary>All {len(exact)} exact-name matches that passed</summary>\n\n"
            "| Lines | Recorded and stored path |\n|---|---|\n" +
            "\n".join(f"| {n} | `{p}` |" for n, p, _ in exact) + "\n\n</details>"
        ])
    sections.append("A failed open by `sha512sum` means it could not read the recorded path. "
                    "It says nothing about a file stored under another spelling. "
                    "Neither folder had a content mismatch.")
    return "\n\n".join(sections)
