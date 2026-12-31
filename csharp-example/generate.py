#!/usr/bin/env python3
"""Regenerate the nuget-checksum/v1 examples in a fresh workspace on Linux."""
import base64
import csv
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from zipfile import ZipFile

from global_packages import path_index, path_key, worked_example

HERE = Path(__file__).resolve().parent
ROOTS = ("system.text.json 9.0.1", "newtonsoft.json 13.0.3")
HEADER = b"# nuget-checksum/v1\n"
# The consumer’s working file, then the two files that pack writes into a package.
PROJECT, DEPENDENCIES, FILES = "packages.sum", "dependencies.sum", "files.sum"
SOURCE = "https://api.nuget.org/v3/index.json"
WHEEL = "six 1.17.0"


def run(*args, **kwargs):
    return subprocess.run(args, check=True, **kwargs)


def restore(work):
    project = work / "project"
    project.mkdir()
    for filename in ("Example.csproj", "Program.cs"):
        shutil.copyfile(HERE / filename, project / filename)
    env = dict(os.environ, NUGET_PACKAGES=str(work / "global-packages"))
    run("dotnet", "restore", "--no-http-cache", "--source", SOURCE, cwd=project, env=env)
    assets = json.loads((project / "obj/project.assets.json").read_bytes())
    graph = sorted(key.lower().replace("/", " ") for key, info in assets["libraries"].items()
                   if info["type"] == "package")
    if not set(ROOTS).issubset(graph):
        raise ValueError(graph)
    run("dotnet", "build", "--no-restore", cwd=project, env=env)
    location = run("dotnet", "nuget", "locals", "global-packages", "--list",
                   cwd=project, env=env, stdout=subprocess.PIPE, text=True)
    cache = Path(location.stdout.strip().split(": ", 1)[1])
    if cache not in map(Path, assets["packageFolders"]):
        raise ValueError(f"Restore did not use the global packages folder: {cache}")
    return graph, cache


def lower_bound(version_range):
    """Return the inclusive lower bound that a dependencies.sum entry records."""
    text = version_range.strip()
    lower = text.lstrip("[").split(",")[0].rstrip("]").strip()
    if text.startswith("(") or not lower:
        raise ValueError(f"No inclusive lower bound: {version_range!r}")
    # These two nuspecs only use already normalized stable, three-part versions.
    if not re.fullmatch(r"(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}", lower):
        raise ValueError(f"Unexpected lower bound: {version_range!r}")
    return lower


def dependencies(nuspec):
    # Preserve the complete XML fragment, including its indentation and empty groups.
    xml = nuspec.decode("utf-8-sig").replace("\r\n", "\n")
    fragment = re.search(r"^ *<dependencies>.*?</dependencies>", xml, re.M | re.S)
    targets = set()
    for dep in ET.fromstring(xml).findall(".//{*}dependencies//{*}dependency"):
        targets.add(dep.attrib["id"].lower() + " " + lower_bound(dep.attrib.get("version", "")))
    return (fragment.group() + "\n" if fragment else ""), targets


def digests(target, data):
    return [f"{target} sha512:{hashlib.sha512(data).hexdigest()}",
            f"{target} sha3-512:{hashlib.sha3_512(data).hexdigest()}"]


def sized_target(target, data):
    return [f"{target} size:{len(data)}", *digests(target, data)]


def parse_line(line):
    if b"\r" in line or b"\n" in line or line.startswith(b"#"):
        raise ValueError(f"Invalid checksum line: {line!r}")
    target, _, fact = line.rpartition(b" ")
    name, _, rest = target.partition(b" ")
    version, slash, path = rest.partition(b"/")
    key, _, value = fact.partition(b":")
    if (not name or not version or b" " in version or (slash and not path)
            or not key or not value):
        raise ValueError(f"Invalid checksum line: {line!r}")
    if key == b"size" and (not re.fullmatch(rb"0|[1-9][0-9]{0,18}", value)
                           or int(value) > 2**63 - 1):
        raise ValueError(f"Invalid size: {value!r}")
    if key in (b"sha512", b"sha3-512") and not re.fullmatch(rb"[0-9a-f]{128}", value):
        raise ValueError(f"Invalid digest for {key!r}")
    # The empty path puts a package before its files for the same ID and version.
    return (name, version, path), key, value


def serialize(lines, *, filename):
    """Write the one sorted form of a file, with one line per target and key."""
    if filename not in (PROJECT, DEPENDENCIES, FILES):
        raise ValueError(filename)
    groups = {}
    for line in lines:
        target, key, value = parse_line(line.encode("utf-8"))
        facts = groups.setdefault(target, {})
        if facts.setdefault(key, value) != value:
            raise ValueError(f"Conflicting values for {target!r} and {key!r}")

    if filename == FILES:
        path_index(path.decode("utf-8") for _, _, path in groups)
    output = bytearray(HEADER)
    for (name, version, path), facts in sorted(groups.items()):
        target = name + b" " + version + (b"/" + path if path else b"")
        if filename == FILES and not path:
            raise ValueError(f"Expected a file target: {target!r}")
        if filename == FILES and (path == b"files.sum" or path.endswith(b"/")):
            raise ValueError(f"Cannot list {path!r} in files.sum")
        needs_size = filename == FILES or not path
        if needs_size and b"size" not in facts:
            raise ValueError(f"Missing size for {target!r}")
        if not needs_size and b"size" in facts:
            raise ValueError(f"Unexpected size for {target!r}")
        for key in sorted(facts, key=lambda k: (k != b"size", k)):
            output.extend(target + b" " + key + b":" + facts[key] + b"\n")
    return bytes(output)


# The lines that every package entry needs, as a path within the package and a key.
REQUIRED = {
    PROJECT: ((b"", b"size"), (b"", b"sha512"), (b"files.sum", b"sha512")),
    DEPENDENCIES: ((b"", b"size"), (b"", b"sha3-512"), (b"", b"sha512"),
                   (b"files.sum", b"sha3-512"), (b"files.sum", b"sha512")),
}
REQUIRED_FILE_KEYS = (b"size", b"sha3-512", b"sha512")


def read(data, *, filename):
    """Read a checksum file under the rules for its name and return its sorted form.

    packages.sum accepts any order and identical duplicate lines. The two in-package
    files accept only the bytes that a writer produces, because those bytes are hashed.
    Every entry in any of the three files needs all of its required lines.
    """
    if not data.startswith(HEADER) or not data.endswith(b"\n"):
        raise ValueError(f"Invalid header or final line in {filename}")
    written = serialize(data[len(HEADER):-1].decode("utf-8").split("\n")
                        if len(data) > len(HEADER) else [], filename=filename)
    if filename != PROJECT and written != data:
        raise ValueError(f"{filename} must be sorted with one line per target and key")
    groups = {}
    for line in written[len(HEADER):].splitlines():
        (name, version, path), key, _ = parse_line(line)
        if filename == FILES:
            groups.setdefault((name, version, path), set()).add(key)
        else:
            groups.setdefault((name, version), set()).add((path, key))
    required = set(REQUIRED_FILE_KEYS if filename == FILES else REQUIRED[filename])
    for target, facts in groups.items():
        if facts != required:
            raise ValueError(f"Incomplete entry or unexpected facts in {filename}: {target!r}")
    if filename == FILES and len({target[:2] for target in groups}) > 1:
        raise ValueError("Expected files from one package version")
    return written


def shared_facts(files):
    """Return the facts that more than one checksum file records, after checking they agree."""
    seen, shared = {}, {}
    for name, data in files.items():
        for line in read(data, filename=Path(name).name).decode("utf-8").splitlines()[1:]:
            target, _, fact = line.rpartition(" ")
            key, _, value = fact.partition(":")
            first, expected = seen.setdefault((target, key), (name, value))
            if value != expected:
                raise ValueError(f"{name} and {first} disagree on {target} {key}")
            if first != name:
                shared.setdefault((target, key), {first}).add(name)
    return shared


COMMONS_DAY = b"# nuget-commons-day/v1\n"
# The five lines of a package version in a commons day file, in their fixed order.
COMMONS_SLOTS = ((b"", b"size"), (b"", b"sha3-512"), (b"", b"sha512"),
                 (b"files.sum", b"sha3-512"), (b"files.sum", b"sha512"))


def commons_lines(target, facts):
    """Return a package's day-file lines: its packages.sum lines with the ID replaced by its SHA-512."""
    name, version = target.encode("utf-8").split(b" ")
    hashed = b"sha512:" + hashlib.sha512(name).hexdigest().encode()
    values = {}
    for line in facts:
        (n, v, path), key, value = parse_line(line.encode("utf-8"))
        if (n, v) == (name, version):
            values[path, key] = value
    if set(values) != set(COMMONS_SLOTS):
        raise ValueError(f"Expected the five commons facts for {target!r}")
    lines = [hashed + b" " + version + (b"/" + path if path else b"") + b" " + key + b":" + values[path, key]
             for path, key in COMMONS_SLOTS]
    # Sorted by hashed ID, then version bytes, then the fixed slot order.
    return (hashed, version), lines, target


def package_dir(target):
    return Path("packages", *target.split())


def archive_contents(archive, target):
    lines, seen = [], set()
    for entry in archive.infolist():
        path = entry.orig_filename
        if entry.is_dir() or path == "files.sum":
            continue
        # A name listed twice is an error even when both entries have the same bytes.
        if path in seen:
            raise ValueError(f"Duplicate entry name: {path!r}")
        seen.add(path)
        if (path != entry.filename or path.startswith("/") or ".." in path.split("/")
                or any(c in path for c in "\n\r")):
            raise ValueError(f"Unexpected entry name: {path!r}")
        lines.extend(sized_target(f"{target}/{path}", archive.read(entry)))
    return serialize(lines, filename="files.sum")


def project_lines(facts):
    """Keep the three required lines for a package: size, sha512 and the files.sum sha512."""
    return [line for line in facts if not line.rsplit(" ", 1)[1].startswith("sha3-512:")]


def download(work, target):
    name, version = target.split()
    filename = f"{name}.{version}.nupkg"
    archive = work / "archives" / filename
    url = f"https://api.nuget.org/v3-flatcontainer/{name}/{version}/{filename}"
    print(f"Downloading {url}", flush=True)
    run("curl", "-fsSL", "--retry", "3", "-o", archive, url)
    with ZipFile(archive) as z:
        entries = z.infolist()
        names = [entry.orig_filename for entry in entries]
        if len(names) != len(set(names)):
            raise ValueError(f"Duplicate central directory name in {filename}")
        contents = archive_contents(z, target)
        folder = work / package_dir(target)
        folder.mkdir(parents=True)
        (folder / "files.sum").write_bytes(contents)
        [spec] = [p for p in names if p.lower().endswith(".nuspec")]
        nuspec = z.read(spec)
        meta = ET.fromstring(nuspec).find("{*}metadata")
        display = meta.findtext("{*}id")
        if display.lower() != name or meta.findtext("{*}version").lower() != version:
            raise ValueError(f"Unexpected nuspec in {filename}")
        repository = meta.find("{*}repository")
        commit = None if repository is None else repository.get("commit")
    data = archive.read_bytes()
    facts = sized_target(target, data) + digests(target + "/files.sum", contents)
    return dict(display=display, version=version, count=len(names), size=len(data),
                encoded=[p for p in names if re.search(r"%[0-9a-fA-F]{2}", p)],
                facts=facts, nuspec=nuspec, commit=commit)


def wheel(work):
    """Download a real wheel and check every row of its RECORD against the archive."""
    name, version = WHEEL.split()
    result = run("curl", "-fsSL", "--retry", "3", "--compressed",
                 f"https://pypi.org/pypi/{name}/{version}/json", stdout=subprocess.PIPE)
    [file] = [u for u in json.loads(result.stdout)["urls"] if u["packagetype"] == "bdist_wheel"]
    archive = work / "archives" / file["filename"]
    print(f"Downloading {file['url']}", flush=True)
    run("curl", "-fsSL", "--retry", "3", "-o", archive, file["url"])
    data = archive.read_bytes()
    sha256 = hashlib.sha256(data).hexdigest()
    if sha256 != file["digests"]["sha256"]:
        raise ValueError(f"PyPI digest mismatch for {archive.name}")
    relative = Path("python-example", f"{name}-{version}.dist-info", "RECORD")
    own = Path(*relative.parts[1:]).as_posix()
    with ZipFile(archive) as z:
        record = z.read(own)
        if b"\r" in record or not record.endswith(b"\n"):
            raise ValueError("Unexpected line endings in RECORD")
        rows = list(csv.reader(record.decode("utf-8").splitlines()))
        if sorted(row[0] for row in rows) != sorted(
                entry.filename for entry in z.infolist() if not entry.is_dir()):
            raise ValueError("RECORD does not list exactly the files in the wheel")
        for path, digest, size in rows:
            content = z.read(path)
            encoded = base64.urlsafe_b64encode(hashlib.sha256(content).digest()).rstrip(b"=")
            expected = ("", "") if path == own else ("sha256=" + encoded.decode(), str(len(content)))
            if (digest, size) != expected:
                raise ValueError(f"RECORD mismatch for {path}")
    (work / relative).parent.mkdir(parents=True)
    (work / relative).write_bytes(record)
    return dict(filename=archive.name, sha256=sha256, rows=len(rows), record=relative, own=own)


def generate(work, graph):
    (work / "archives").mkdir()
    packages = {t: download(work, t) for t in graph}
    for root in ROOTS:
        xml, deps = dependencies(packages[root]["nuspec"])
        packages[root].update(xml=xml, deps=deps)
        lines = []
        for target in sorted(deps):
            if target not in packages:
                packages[target] = download(work, target)
            lines.extend(packages[target]["facts"])
        path = work / package_dir(root) / DEPENDENCIES
        path.write_bytes(serialize(lines, filename=path.name))
    project, commons = [], []
    for target in graph:
        facts = packages[target]["facts"]
        project.extend(project_lines(facts))
        commons.append(commons_lines(target, facts))
    (work / PROJECT).write_bytes(serialize(project, filename=PROJECT))
    shared = shared_facts({name: (work / name).read_bytes() for name in
                           [PROJECT, *(str(package_dir(root) / DEPENDENCIES) for root in ROOTS)]})
    commons.sort()
    (work / "commons.txt").write_bytes(COMMONS_DAY + b"".join(
        line + b"\n" for _, lines, _ in commons for line in lines))
    return packages, commons, shared


def names(items):
    items = list(items)
    return items[0] if len(items) == 1 else ", ".join(items[:-1]) + " and " + items[-1]


def same_commit(packages, root):
    """List the dependencies whose nuspec names the same repository commit as the root."""
    commit = packages[root]["commit"]
    return [t for t in sorted(packages[root]["deps"]) if commit and packages[t]["commit"] == commit]


def report(work, graph, packages, inputs, results, shared):
    sections = ["# nuget-checksum/v1 examples", "## 1. Project graph"]
    add = sections.append

    def block(text, language="text"):
        if not text.endswith("\n"):
            raise ValueError("Missing final LF")
        add(f"```{language}\n{text}```")

    def example(path):
        add(f"[`{path}`]({path})")
        block((work / path).read_bytes().decode("utf-8"))

    def title(target):
        info = packages[target]
        return info["display"] + " " + info["version"]

    add("The project graph contains the packages from `obj/project.assets.json` after "
        "restoring the [net8.0 console project](Example.csproj). Archive sizes count the "
        "bytes downloaded from the nuget.org flat container. Entry counts come from the ZIP central directory.")
    rows = ["| Package ID | Version | .nupkg bytes | Entries |", "|---|---|---:|---:|"]
    for target in graph:
        info = packages[target]
        rows.append("| {display} | {version} | {size} | {count} |".format(**info))
    add("\n".join(rows))
    add("## 2. Project checksum file")
    add("The [format decisions](../README.md#line-order) put `size` first and compare other "
        "keys in byte order, so `sha3-512` precedes `sha512` when both appear. A `files.sum` "
        "digest covers its header and final LF along with all the intervening bytes.")
    add("Each package has three lines, and all three are required. They are the package "
        "`size`, the package `sha512` and the `sha512` of its `files.sum`. This client "
        "generated `files.sum` for every package from the full archive, which is what restore "
        "does for an embedded-signature-style package that it downloads in full. No log exists "
        "yet, so nothing validated these values against a log record.")
    example(PROJECT)
    add("## 3. Direct references")
    add("Newtonsoft.Json and System.Text.Json are embedded-signature-style packages. Neither "
        "archive contains `dependencies.sum` or `files.sum`. Each `dependencies.sum` below is "
        "a reconstruction using all currently published lower bounds, computed here "
        "from the nuspec. Each `files.sum` is the detached list that the registry computes for "
        "an existing package, computed here from the published archive. The [local repacks]"
        "(../repacked/REPORT.md) demonstrate the in-package form with different archive bytes. "
        "See the [two forms of "
        "`files.sum`](../README.md#two-forms-of-filessum).")
    add("Each dependency file has one entry for each dependency across all nuspec groups, "
        "including frameworks outside the project graph. A bare version is an inclusive lower "
        "bound, and every dependency in these two nuspecs has one. Repeated ID and version "
        "pairs appear once. The XML excerpts preserve the original indentation and use LF "
        "line endings.")
    for target in ROOTS:
        add(f"### {title(target)}")
        add("#### Nuspec dependency groups")
        block(packages[target]["xml"], "xml")
        add("#### Dependency file")
        count = len(packages[target]["deps"])
        commit = packages[target]["commit"]
        siblings = same_commit(packages, target)
        note = ("`pack` leaves a dependency out when it cannot find a digest for it in "
                "`packages.sum` or the log, which is the usual case for a package built in the "
                f"same release. Every dependency of {title(target)} is published now, so this "
                f"file lists all {count} dependencies from the nuspec. ")
        if siblings:
            note += (f"{names(map(title, siblings))} name the same repository commit in their "
                     f"nuspecs as {title(target)} (`{commit}`). A common commit suggests a "
                     "shared release. It cannot tell us whether the digests were available "
                     "when the package was built.")
        elif commit:
            note += (f"None of them names the repository commit in the {title(target)} "
                     f"nuspec (`{commit}`), so nothing here points to a dependency from the "
                     "same release.")
        else:
            note += (f"The {title(target)} nuspec names no repository commit, so these "
                     "examples have no evidence either way.")
        add(note)
        example(package_dir(target) / DEPENDENCIES)
        add(f"#### Detached files.sum for {title(target)}")
        example(package_dir(target) / FILES)
    add("### Facts shared between files")
    add("Restore checks each restored package against the `dependencies.sum` of the packages "
        "that depend on it. The generator makes the same comparison across `packages.sum` and "
        "both dependency files.")
    both = [fact for fact, files in shared.items() if PROJECT not in files]
    for root in ROOTS:
        found = sorted({target for (target, _), files in shared.items()
                        if str(package_dir(root) / DEPENDENCIES) in files and "/" not in target})
        facts = sorted(key for (target, key), files in shared.items()
                       if str(package_dir(root) / DEPENDENCIES) in files
                       and PROJECT in files and target.split("/")[0] in found)
        if not found:
            add(f"No package in the project graph has an entry in the dependency file for "
                f"{title(root)}.")
            continue
        if facts != sorted(["sha512", "sha512", "size"] * len(found)):
            raise ValueError(f"Unexpected shared facts for {root}: {facts}")
        text = (f"{names(map(title, found))} {'are' if len(found) > 1 else 'is'} in the project "
                f"graph and in the dependency file for {title(root)}. All {len(facts)} facts "
                "that the dependency file shares with `packages.sum` match. They are the "
                "package `size`, the package `sha512` and the `sha512` of `files.sum` for each "
                "package.")
        if set(found) & set(same_commit(packages, root)):
            text += (" The same-commit note above applies to "
                     f"{names(title(t) for t in found if t in same_commit(packages, root))}. "
                     f"If `pack` had left those entries out, {title(root)} would give restore "
                     "nothing to compare, and `packages.sum` and the log would cover those "
                     "packages.")
        add(text)
    add("No package version appears in both dependency files, so these examples do not exercise "
        "the rule that two `dependencies.sum` files must agree." if not both else
        f"The two dependency files share {len(both)} facts, and all of them match.")
    add("## 4. Other packages in the project graph")
    add("These packages are also embedded-signature-style. Both lists are detached.")
    for target in graph:
        if target not in ROOTS:
            add(f"### {title(target)}")
            example(package_dir(target) / "files.sum")
    add("## 5. Checksum commons")
    add("This sample day file holds the whole project graph in one file. A real day file holds "
        "the packages first published on one UTC day. Each package has five lines: its "
        "`packages.sum` facts, with the ID replaced by `sha512:` and the SHA-512 of the "
        "lower-case ID. The lines are ordered by hashed ID, then by version bytes, then in "
        "the fixed order size, package `sha3-512`, package `sha512`, `files.sum` `sha3-512`, "
        "`files.sum` `sha512`.")
    example("commons.txt")
    add("### Identifier inputs")
    add("Packages are listed in day-file order. Hash exactly the UTF-8 text inside each code "
        "span, without quotes, a BOM or a trailing newline.")
    rows = ["| Package | Digest input |", "|---:|---|"]
    for i, (_, _, target) in enumerate(inputs, 1):
        rows.append(f"| {i} | `{target.split()[0]}` |")
    add("\n".join(rows))

    add("## 6. Verification")
    add("The archive checks below cover the full downloads. The [global packages folder "
        "example](../README.md#global-packages-folder) separately checks which listed files "
        "NuGet stored locally, including the two nuspecs stored in lowercase.")
    count = sum(p["count"] for p in packages.values())
    encoded = sum(len(p["encoded"]) for p in packages.values())
    add(f"All {len(packages)} archives matched their nuget.org catalog entries. All {count} "
        "uncompressed entries passed both digest checks and the byte count check. Each archive "
        "included `[Content_Types].xml`, `_rels/.rels`, a `.psmdcp` file and `.signature.p7s`. "
        f"The {encoded} names containing `%2B` retain those literal characters. No names were decoded, "
        "renamed or excluded in these examples. No duplicate entry names were found.")
    add("### Supporting contents files")
    add("These files supply the remaining contents digests in the two dependency files. "
        "The packages occur only in dependency groups outside the project graph.")
    add("\n".join(f"- [{title(t)}]({package_dir(t)}/files.sum)"
                  for t in sorted(packages.keys() - set(graph))))
    add("### Commands and results")
    add("Run [generate.py](generate.py) from this directory on Linux with Python 3, "
        "the .NET SDK, curl, Bash, jq, Info-ZIP, coreutils, sed and OpenSSL. "
        "The script restores in a temporary directory and downloads all archives separately. "
        "It also downloads one Python wheel from PyPI for the [`RECORD` example]"
        "(../README.md#python-wheel-record). "
        "It runs [verify.sh](verify.sh) in that directory before publishing any examples.")
    block("python3 generate.py\n", "sh")
    add("The verifier extracts complete archives so that shell patterns cannot affect "
        "which entries are checked. It uses the registration leaf to find each catalog "
        "entry, decodes the base64 `packageHash` into hex and compares it with the output "
        "of `sha512sum`. It rebuilds the expected files and checks them byte for byte with `cmp`.")
    commands, extraction = (HERE / "verify.sh").read_text().split("# Extraction example\n")
    line_count = packages[ROOTS[1]]["count"]
    lines = results.splitlines(keepends=True)
    if sum(line.endswith(": OK\n") for line in lines[-line_count:]) != line_count:
        raise ValueError("Unexpected sha512sum -c results")
    add("<details>\n<summary>Full verification commands before the extraction example</summary>")
    block(commands.rstrip() + "\n", "bash")
    add("</details>")
    block("".join(lines[:-line_count]))
    add("### Check an extracted folder with sha512sum")
    add("The verifier extracted Newtonsoft.Json 13.0.3 directly with `unzip`. "
        "The following commands start in the same staging directory.")
    block(extraction, "bash")
    block("".join(lines[-line_count:]))
    add(f"All {line_count} entries passed. No entries were missing from the extracted folder.")
    return ("\n\n".join(sections) + "\n").encode("utf-8")


def ordering_example(work):
    """Attach real facts to invented targets. Specify the answer independently of serialize."""
    def facts(path):
        result = {}
        for line in (work / path).read_text(encoding="utf-8").splitlines()[1:]:
            target, fact = line.rsplit(" ", 1)
            result[target, fact.partition(":")[0]] = fact
        return result

    project = facts(PROJECT)
    # Each invented target takes the three required lines of one real package.
    invented = {"newtonsoft.json 10.0.0": "system.text.json 9.0.1",
                "newtonsoft.json 9.0.0": "newtonsoft.json 13.0.3",
                "newtonsoft.json 9.0.0-preview.1": "system.text.encodings.web 9.0.1",
                "newtonsoft.json.bson 9.0.0": "system.io.pipelines 9.0.1"}
    ordered = []
    for target, source in invented.items():
        ordered += [target + " " + project[source, "size"],
                    target + " " + project[source, "sha512"],
                    target + "/files.sum " + project[source + "/files.sum", "sha512"]]
    scrambled = [ordered[i] for i in (9, 4, 11, 0, 7, 2, 5, 10, 1, 8, 3, 6, 0)]
    expected = HEADER + ("\n".join(ordered) + "\n").encode()
    body = HEADER + ("\n".join(scrambled) + "\n").encode()
    if read(body, filename=PROJECT) != expected:
        raise ValueError("README ordering example failed")
    for filename in (DEPENDENCIES, FILES):
        try:
            read(body, filename=filename)
        except ValueError:
            continue
        raise ValueError(f"The scrambled lines must be invalid as {filename}")
    return "\n".join(scrambled) + "\n", expected.decode()


def readme(work, results, count, cache, packages, python):
    """Refresh only the marked block, keeping the format decisions in README.md."""
    path = HERE.parent / "README.md"
    begin = "<!-- BEGIN generated examples -->"
    end = "<!-- END generated examples -->"
    before, current = path.read_text(encoding="utf-8").split(begin)
    _, after = current.split(end)
    sections = []

    def block(text, language="text"):
        if not text.endswith("\n"):
            raise ValueError("Missing LF in README block")
        sections.append(f"```{language}\n{text}```")

    def example(title, relative):
        label = f"csharp-example/{relative}"
        sections.extend([f"### {title}", f"[`{label}`]({label})"])
        block((work / relative).read_bytes().decode("utf-8"))

    sections.append("## Ordering test case")
    sections.append("These invented targets use real sizes and digests from unrelated inputs. "
                    "The scrambled input is out of order and repeats one line. A reader accepts "
                    "it as the body of a consumer’s `packages.sum`, and a writer produces the "
                    "expected result from it. The same lines are invalid in `dependencies.sum` "
                    "or `files.sum`, where a reader accepts only the sorted form with no "
                    "duplicates. Each package has its three required lines.")
    scrambled, expected = ordering_example(work)
    sections.append("### Scrambled input")
    block(scrambled)
    sections.append("### Expected result")
    block(expected)
    sections.append("### Ordering file paths and keys")
    sections.append("These invented paths reuse two real files. A strict reader rejects "
                    "the scrambled input below. A writer puts the shorter path first and "
                    "sorts both sets of digest keys after the size.")
    entries = (work / package_dir(ROOTS[1]) / FILES).read_text().splitlines()[1:]
    ordered = []
    for name, path in (("LICENSE.md", "docs/A file"), ("README.md", "docs/A file.md")):
        ordered.extend(line.replace("/" + name + " ", "/" + path + " ") for line in entries
                       if line.startswith(ROOTS[1] + "/" + name + " "))
    block(HEADER.decode() + "\n".join(reversed(ordered)) + "\n")
    sections.append("The expected file follows.")
    block(serialize(ordered, filename=FILES).decode())
    sections.append("### Invalid files.sum with an ASCII case collision")
    sections.append("This invented example gives two paths the same bytes from the "
                    "Newtonsoft.Json nuspec. The paths differ only by ASCII case. A reader "
                    "must reject the entire list even though the file contents match.")
    target = ROOTS[1]
    source = work / package_dir(target) / "files.sum"
    original = "Newtonsoft.Json.nuspec"
    stored = "newtonsoft.json.nuspec"
    lines = [line for line in source.read_text().splitlines()
             if line.rsplit(" ", 1)[0] == f"{target}/{original}"]
    duplicate = [line.replace(original, stored) for line in lines]
    block(HEADER.decode() + "\n".join(lines + duplicate) + "\n")
    sections.append("### Successful lookup across a case difference")
    index = path_index({line.rsplit(" ", 1)[0].split("/", 1)[1]
                        for line in source.read_text().splitlines()[1:]})
    match = index[path_key(stored)]
    sections.append(f"In the real list, only `{match}` appears. The lookup for the stored "
                    f"path `{stored}` returns that one entry. Its size and both digests match "
                    "the stored file. The archive spelling stays in the list.")
    targets = [(t, packages[t]["display"] + " " + packages[t]["version"])
               for t in reversed(ROOTS)]
    sections.append(worked_example(work, cache, targets))
    sections.append("## Complete examples")
    sections.append("The [net8.0 project](csharp-example/Example.csproj) restores four "
                    "packages. Newtonsoft.Json 13.0.3 and System.Text.Json 9.0.1 are "
                    "embedded-signature-style packages, so their archives contain neither "
                    "`dependencies.sum` nor `files.sum`. The `dependencies.sum` below is the "
                    "list reconstructed from all published lower bounds. The "
                    "[detached lists](csharp-example/checksum-examples.md#3-direct-references) "
                    "are the `files.sum` files that the registry computes for existing packages. "
                    "All of them were computed here from the published archives. No log exists "
                    "yet, so there is no log record to compare them with. The [test repacks]"
                    "(repacked/REPORT.md) contain both lists. They have no published counterparts.")
    sections.append("The `csharp-example/packages` folder stores these examples by package ID "
                    "and version. It does not follow the [cache layout](#cache-layout).")
    example("Project packages.sum", PROJECT)
    folder = package_dir(ROOTS[1])
    example("Newtonsoft.Json 13.0.3 dependencies.sum", folder / DEPENDENCIES)
    example("Newtonsoft.Json 13.0.3 detached files.sum", folder / FILES)
    sections.append("### Check a full ZIP extraction")
    sections.append("Extract Newtonsoft.Json 13.0.3 with `unzip`, copy the detached `files.sum` "
                    "into the extracted directory and run this command there. The two spaces "
                    "between the digest and path produce the input format for `sha512sum`.")
    [command] = [line for line in (HERE / "verify.sh").read_text().splitlines()
                 if line.endswith("| sha512sum -c")]
    block(command + "\n", "sh")
    block("".join(results.splitlines(keepends=True)[-count:]))
    sections.append(f"All {count} entries passed. No files were missing.")
    sections.append("### Commons day file")
    sections.append("This example puts the whole project graph in one sample day file, although "
                    "the packages were released on different days. Each package has its five "
                    "`packages.sum` facts with the ID replaced by its SHA-512. The "
                    "[identifier inputs](csharp-example/checksum-examples.md#identifier-inputs) "
                    "are listed in day-file order.")
    sections.append("[`csharp-example/commons.txt`](csharp-example/commons.txt)")
    block((work / "commons.txt").read_bytes().decode("utf-8"))
    sections.append("## Python wheel RECORD")
    sections.append(f"`{python['filename']}` is the wheel for {WHEEL} from PyPI. Its `RECORD` file "
                    "has one row for every file in the wheel. A row holds the path, a SHA-256 "
                    "digest in URL-safe base64 without padding, and the size in bytes. The row "
                    f"for `{python['own']}` has an empty digest and size, in the same way that "
                    f"`files.sum` leaves itself out. The other {python['rows'] - 1} rows matched "
                    "the files in the wheel, and the wheel has no file without a row.")
    sections.append(f"The SHA-256 of the wheel is `{python['sha256']}`, which matched the value "
                    "from the PyPI JSON API. PyPI publishes that archive digest. It does not "
                    "give a separate digest for the list in that response.")
    sections.append(f"[`{python['record'].as_posix()}`]({python['record'].as_posix()})")
    block((work / python["record"]).read_bytes().decode("utf-8"))
    return (before + begin + "\n\n" + "\n\n".join(sections) + "\n\n" + end + after).encode()


def main():
    with tempfile.TemporaryDirectory(prefix="nuget-checksum-") as tmp:
        work = Path(tmp)
        graph, cache = restore(work)
        packages, inputs, shared = generate(work, graph)
        python = wheel(work)
        result = run("bash", HERE / "verify.sh", cwd=work, stdout=subprocess.PIPE, text=True)
        print(result.stdout, end="")
        markdown = report(work, graph, packages, inputs, result.stdout, shared)
        overview = readme(work, result.stdout, packages[ROOTS[1]]["count"], cache, packages,
                          python)
        for path in [*work.glob("packages/*/*/*.sum"), work / "commons.txt", work / "packages.sum"]:
            dest = HERE / path.relative_to(work)
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, dest)
        dest = HERE.parent / python["record"]
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(work / python["record"], dest)
        (HERE / "checksum-examples.md").write_bytes(markdown)
        (HERE.parent / "README.md").write_bytes(overview)


if __name__ == "__main__":
    main()
