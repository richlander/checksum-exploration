#!/usr/bin/env python3
"""Regenerate the nuget-checksum-v1 examples in a fresh workspace on Linux."""
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOTS = ("system.text.json 9.0.1", "newtonsoft.json 13.0.3")
HEADER = b"# nuget-checksum-v1\n"
SOURCE = "https://api.nuget.org/v3/index.json"


def run(*args, **kwargs):
    return subprocess.run(args, check=True, **kwargs)


def restore(work):
    project = work / "project"
    project.mkdir()
    for filename in ("Example.csproj", "Program.cs"):
        shutil.copyfile(HERE / filename, project / filename)
    run("dotnet", "restore", "--no-http-cache", "--source", SOURCE,
        "--packages", work / "restore", cwd=project)
    assets = json.loads((project / "obj/project.assets.json").read_bytes())
    graph = sorted(key.lower().replace("/", " ") for key, info in assets["libraries"].items()
                   if info["type"] == "package")
    if not set(ROOTS).issubset(graph):
        raise ValueError(graph)
    run("dotnet", "build", "--no-restore", cwd=project)
    return graph


def dependencies(nuspec):
    # Preserve the complete XML fragment, including its indentation and empty groups.
    xml = nuspec.decode("utf-8-sig").replace("\r\n", "\n")
    fragment = re.search(r"^ *<dependencies>.*?</dependencies>", xml, re.M | re.S)
    targets = set()
    for dep in ET.fromstring(xml).findall(".//{*}dependencies//{*}dependency"):
        lower = dep.attrib["version"].lstrip("[(").split(",")[0].rstrip("]").strip()
        # These two nuspecs only use already normalized stable, three-part versions.
        if not re.fullmatch(r"(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}", lower):
            raise ValueError(f"Unexpected lower bound: {lower}")
        targets.add(dep.attrib["id"].lower() + " " + lower)
    return fragment.group() + "\n", targets


def digests(target, data):
    return [f"{target} sha512:{hashlib.sha512(data).hexdigest()}",
            f"{target} sha3-512:{hashlib.sha3_512(data).hexdigest()}"]


def sized_target(target, data):
    return [f"{target} size:{len(data)}", *digests(target, data)]


KEY_ORDER = {b"size": 0, b"sha512": 1, b"sha3-512": 2}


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
    # The empty path puts a package before its files for the same ID and version.
    return (name, version, path), key, value


def serialize(lines, *, filename):
    if filename not in ("packages.sum", "files.sum"):
        raise ValueError(filename)
    groups = {}
    for line in lines:
        target, key, value = parse_line(line.encode("utf-8"))
        facts = groups.setdefault(target, {})
        if facts.setdefault(key, value) != value:
            raise ValueError(f"Conflicting values for {target!r} and {key!r}")

    output = bytearray(HEADER)
    for (name, version, path), facts in sorted(groups.items()):
        target = name + b" " + version + (b"/" + path if path else b"")
        if filename == "files.sum" and not path:
            raise ValueError(f"Expected a file target: {target!r}")
        needs_size = filename == "files.sum" or not path
        if needs_size and b"size" not in facts:
            raise ValueError(f"Missing size for {target!r}")
        if not needs_size and b"size" in facts:
            raise ValueError(f"Unexpected size for {target!r}")
        for key in sorted(facts, key=lambda k: (KEY_ORDER.get(k, len(KEY_ORDER)), k)):
            output.extend(target + b" " + key + b":" + facts[key] + b"\n")
    return bytes(output)


def commons_row(target, facts):
    name = target.split()[0]
    first, second = [hashlib.sha512(s.encode("utf-8")).hexdigest() for s in (name, target)]
    fields = {}
    for line in facts:
        owner, fact = line.rsplit(" ", 1)
        if owner == target:
            fields[fact.partition(":")[0]] = fact
    row = " ".join((first, second, fields["size"], fields["sha512"], fields["sha3-512"]))
    return row.encode("utf-8"), name, target


def package_dir(target):
    return Path("packages", *target.split())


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
        lines = []
        for entry in entries:
            path = entry.orig_filename
            if (path != entry.filename or path.startswith("/") or ".." in path.split("/")
                    or any(c in path for c in "\n\r")):
                raise ValueError(f"Unexpected entry name: {path!r}")
            lines.extend(sized_target(f"{target}/{path}", z.read(entry)))
        contents = serialize(lines, filename="files.sum")
        folder = work / package_dir(target)
        folder.mkdir(parents=True)
        (folder / "files.sum").write_bytes(contents)
        [spec] = [p for p in names if p.lower().endswith(".nuspec")]
        nuspec = z.read(spec)
        meta = ET.fromstring(nuspec).find("{*}metadata")
        display = meta.findtext("{*}id")
        if display.lower() != name or meta.findtext("{*}version").lower() != version:
            raise ValueError(f"Unexpected nuspec in {filename}")
    data = archive.read_bytes()
    facts = sized_target(target, data) + digests(target + "/files.sum", contents)
    return dict(display=display, version=version, count=len(names), size=len(data),
                encoded=[p for p in names if re.search(r"%[0-9a-fA-F]{2}", p)],
                facts=facts, nuspec=nuspec)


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
        path = work / package_dir(root) / "packages.sum"
        path.write_bytes(serialize(lines, filename=path.name))
    project, commons = [], []
    for target in graph:
        facts = packages[target]["facts"]
        project.extend(line for line in facts if " sha3-512:" not in line)
        commons.append(commons_row(target, facts))
    (work / "packages.sum").write_bytes(serialize(project, filename="packages.sum"))
    commons.sort()
    (work / "commons.txt").write_bytes(b"".join(row + b"\n" for row, _, _ in commons))
    return packages, commons


def report(work, graph, packages, inputs, results):
    sections = ["# nuget-checksum-v1 examples", "## 1. Project graph"]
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
    add("Group lines by target. Compare the ID, version and path separately in UTF-8 byte "
        "order. A prefix comes first. Versions compare as strings, so `10.0.0` precedes "
        "`9.0.0`. The package precedes its files for each ID and version.")
    add("Within each target, write `size`, then `sha512`, then `sha3-512`, then other keys "
        "in byte order. Package targets in `packages.sum` and file targets in `files.sum` "
        "require a size. File targets in `packages.sum` carry only digests. Remove identical "
        "duplicates and reject conflicting values for the same target and key.")
    add("Each contents digest covers the complete external `files.sum`, "
        "including its header and final LF. All checksum files use UTF-8 without a BOM and LF line endings.")
    example("packages.sum")
    add("## 3. Direct references")
    add("Each dependency file combines all nuspec groups, including frameworks outside the "
        "project graph. A bare version gives the lower bound. Repeated ID and version pairs "
        "appear once. The XML excerpts preserve the original indentation and use LF line endings.")
    for target in ROOTS:
        add(f"### {title(target)}")
        add("#### Nuspec dependency groups")
        block(packages[target]["xml"], "xml")
        add("#### Dependency file")
        example(package_dir(target) / "packages.sum")
        add("#### Contents file")
        example(package_dir(target) / "files.sum")
    add("## 4. Other packages in the project graph")
    for target in graph:
        if target not in ROOTS:
            add(f"### {title(target)}")
            example(package_dir(target) / "files.sum")
    add("## 5. Checksum commons")
    add("Each row contains the name digest, name-and-version digest, `size`, `sha512` and "
        "`sha3-512`, in that order. Whole rows are in byte order.")
    example("commons.txt")
    add("### Identifier inputs")
    add("Each row corresponds to the same numbered commons row. Hash exactly the UTF-8 text "
        "inside each code span, without quotes, a BOM or a trailing newline.")
    rows = ["| Row | First digest input | Second digest input |", "|---:|---|---|"]
    for i, (_, name, target) in enumerate(inputs, 1):
        rows.append(f"| {i} | `{name}` | `{target}` |")
    add("\n".join(rows))

    add("## 6. Verification")
    count = sum(p["count"] for p in packages.values())
    encoded = sum(len(p["encoded"]) for p in packages.values())
    add(f"All {len(packages)} archives matched their nuget.org catalog entries. All {count} "
        "uncompressed entries passed both digest checks and the byte count check. Each archive "
        "included `[Content_Types].xml`, `_rels/.rels`, a `.psmdcp` file and `.signature.p7s`. "
        f"The {encoded} names containing `%2B` retain those literal characters. No names were decoded, "
        "renamed or excluded. No duplicate entry names were found.")
    add("### Supporting contents files")
    add("These files supply the remaining contents digests in the two dependency files. "
        "The packages occur only in dependency groups outside the project graph.")
    add("\n".join(f"- [{title(t)}]({package_dir(t)}/files.sum)"
                  for t in sorted(packages.keys() - set(graph))))
    add("### Commands and results")
    add("Run [generate.py](generate.py) from this directory on Linux with Python 3, "
        "the .NET SDK, curl, Bash, jq, Info-ZIP, GNU coreutils, sed and OpenSSL. "
        "The script restores in a temporary directory and downloads all archives separately. "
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


def main():
    with tempfile.TemporaryDirectory(prefix="nuget-checksum-") as tmp:
        work = Path(tmp)
        graph = restore(work)
        packages, inputs = generate(work, graph)
        result = run("bash", HERE / "verify.sh", cwd=work, stdout=subprocess.PIPE, text=True)
        print(result.stdout, end="")
        markdown = report(work, graph, packages, inputs, result.stdout)
        for path in [*work.glob("packages/*/*/*.sum"), work / "commons.txt", work / "packages.sum"]:
            dest = HERE / path.relative_to(work)
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, dest)
        (HERE / "checksum-examples.md").write_bytes(markdown)


if __name__ == "__main__":
    main()
