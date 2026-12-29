#!/usr/bin/env python3
"""Regenerate the nuget-checksum/v1 examples in a fresh workspace on Linux."""
import hashlib
import json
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
SOURCE = "https://api.nuget.org/v3/index.json"


def run(*args, **kwargs):
    return subprocess.run(args, check=True, **kwargs)


def restore(work):
    project = work / "project"
    project.mkdir()
    for filename in ("Example.csproj", "Program.cs"):
        shutil.copyfile(HERE / filename, project / filename)
    run("dotnet", "restore", "--no-http-cache", "--source", SOURCE, cwd=project)
    assets = json.loads((project / "obj/project.assets.json").read_bytes())
    graph = sorted(key.lower().replace("/", " ") for key, info in assets["libraries"].items()
                   if info["type"] == "package")
    if not set(ROOTS).issubset(graph):
        raise ValueError(graph)
    run("dotnet", "build", "--no-restore", cwd=project)
    location = run("dotnet", "nuget", "locals", "global-packages", "--list",
                   cwd=project, stdout=subprocess.PIPE, text=True)
    cache = Path(location.stdout.strip().split(": ", 1)[1])
    if cache not in map(Path, assets["packageFolders"]):
        raise ValueError(f"Restore did not use the global packages folder: {cache}")
    return graph, cache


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
    if filename not in ("packages.sum", "files.sum"):
        raise ValueError(filename)
    groups = {}
    for line in lines:
        target, key, value = parse_line(line.encode("utf-8"))
        facts = groups.setdefault(target, {})
        if facts.setdefault(key, value) != value:
            raise ValueError(f"Conflicting values for {target!r} and {key!r}")

    if filename == "files.sum":
        path_index(path.decode("utf-8") for _, _, path in groups)
    output = bytearray(HEADER)
    for (name, version, path), facts in sorted(groups.items()):
        target = name + b" " + version + (b"/" + path if path else b"")
        if filename == "files.sum" and not path:
            raise ValueError(f"Expected a file target: {target!r}")
        if filename == "files.sum" and (path == b"files.sum" or path.endswith(b"/")):
            raise ValueError(f"Cannot list {path!r} in files.sum")
        needs_size = filename == "files.sum" or not path
        if needs_size and b"size" not in facts:
            raise ValueError(f"Missing size for {target!r}")
        if not needs_size and b"size" in facts:
            raise ValueError(f"Unexpected size for {target!r}")
        for key in sorted(facts, key=lambda k: (k != b"size", k)):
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


def archive_contents(archive, target):
    lines = []
    for entry in archive.infolist():
        path = entry.orig_filename
        if entry.is_dir() or path == "files.sum":
            continue
        if (path != entry.filename or path.startswith("/") or ".." in path.split("/")
                or any(c in path for c in "\n\r")):
            raise ValueError(f"Unexpected entry name: {path!r}")
        lines.extend(sized_target(f"{target}/{path}", archive.read(entry)))
    return serialize(lines, filename="files.sum")


def project_lines(facts, *, has_contents):
    for line in facts:
        target, fact = line.rsplit(" ", 1)
        if fact.startswith("sha3-512:"):
            continue
        if has_contents or "/" not in target:
            yield line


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
    data = archive.read_bytes()
    facts = sized_target(target, data) + digests(target + "/files.sum", contents)
    return dict(display=display, version=version, count=len(names), size=len(data),
                encoded=[p for p in names if re.search(r"%[0-9a-fA-F]{2}", p)],
                facts=facts, nuspec=nuspec)


def catalog_day(target):
    # Derive a reproducible day for the sample from the published graph metadata.
    def fetch(url):
        result = run("curl", "-fsSL", "--retry", "3", "--compressed", url,
                     stdout=subprocess.PIPE)
        return json.loads(result.stdout)

    path = target.replace(" ", "/")
    leaf = fetch(f"https://api.nuget.org/v3/registration5-gz-semver2/{path}.json")
    url = leaf["catalogEntry"]
    if not url.startswith("https://api.nuget.org/v3/catalog0/"):
        raise ValueError(url)
    return fetch(url)["created"][:10]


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
        held = (work / package_dir(target) / "files.sum").is_file()
        project.extend(project_lines(facts, has_contents=held))
        commons.append(commons_row(target, facts))
    (work / "packages.sum").write_bytes(serialize(project, filename="packages.sum"))
    commons.sort()
    day = max(catalog_day(t) for t in graph)
    header = f"nuget-commons-day/v1 5 5 {day} {len(commons)}\n".encode()
    (work / "commons.txt").write_bytes(header + b"".join(row + b"\n" for row, _, _ in commons))
    return packages, commons


def report(work, graph, packages, inputs, results):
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
    add("This client computed a detached `files.sum` for every package from the full "
        "archive. For a package whose list the client does not hold, only the package "
        "`size` and `sha512` lines appear.")
    example("packages.sum")
    add("## 3. Direct references")
    add("Newtonsoft.Json and System.Text.Json predate the format. The lists below show "
        "the detached form computed from the published archives. They are unsigned examples "
        "of the list bytes. The dependency lists are also computed examples. "
        "No published package uses the new style yet, so the spec has no real in-package "
        "example. See the [two forms and their claims](../README.md#two-forms-of-filessum).")
    add("Each dependency file combines all nuspec groups, including frameworks outside the "
        "project graph. A bare version gives the lower bound. Repeated ID and version pairs "
        "appear once. The XML excerpts preserve the original indentation and use LF line endings.")
    for target in ROOTS:
        add(f"### {title(target)}")
        add("#### Nuspec dependency groups")
        block(packages[target]["xml"], "xml")
        add("#### Dependency file")
        example(package_dir(target) / "packages.sum")
        add(f"#### Detached files.sum for {title(target)}")
        example(package_dir(target) / "files.sum")
    add("## 4. Other packages in the project graph")
    add("These packages also predate the format. Both lists are detached.")
    for target in graph:
        if target not in ROOTS:
            add(f"### {title(target)}")
            example(package_dir(target) / "files.sum")
    add("## 5. Checksum commons")
    add("This sample day file groups the project graph under its latest UTC catalog creation "
        "date. The header counts five header fields and five fields per package row. "
        "Whole data rows are in byte order.")
    example("commons.txt")
    add("### Identifier inputs")
    add("Row numbers count data rows after the header. Hash exactly the UTF-8 text "
        "inside each code span, without quotes, a BOM or a trailing newline.")
    rows = ["| Row | First digest input | Second digest input |", "|---:|---|---|"]
    for i, (_, name, target) in enumerate(inputs, 1):
        rows.append(f"| {i} | `{name}` | `{target}` |")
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

    project = facts("packages.sum")
    dependency = facts(package_dir(ROOTS[1]) / "packages.sum")
    entries = facts(package_dir(ROOTS[1]) / "files.sum")
    source = "microsoft.csharp 4.3.0"
    base = "newtonsoft.json 9.0.0"
    ordered = [
        "newtonsoft.json 10.0.0 " + project[ROOTS[0], "size"],
        base + " " + dependency[source, "size"],
        base + " " + dependency[source, "sha3-512"],
        base + " " + dependency[source, "sha512"],
        base + "/docs/A file.md " + entries[ROOTS[1] + "/LICENSE.md", "sha512"],
        base + "/docs/B.md " + entries[ROOTS[1] + "/README.md", "sha512"],
        base + "-preview.1 " + project[ROOTS[1], "size"],
        "newtonsoft.json.bson 9.0.0 " + project["system.io.pipelines 9.0.1", "size"],
    ]
    scrambled = [ordered[i] for i in (7, 3, 6, 5, 0, 2, 4, 1, 0)]
    expected = HEADER + ("\n".join(ordered) + "\n").encode()
    if serialize(scrambled, filename="packages.sum") != expected:
        raise ValueError("README ordering example failed")
    return "\n".join(scrambled) + "\n", expected.decode()


def readme(work, results, count, cache, packages):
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
                    "The test exercises ordering and duplicate removal with a subset of facts. "
                    "It omits some required digests to keep the example short.")
    scrambled, expected = ordering_example(work)
    sections.append("### Scrambled input")
    block(scrambled)
    sections.append("### Expected result")
    block(expected)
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
    sections.append("The [net8.0 project](csharp-example/Example.csproj) holds locally "
                    "computed lists for all four packages. Newtonsoft.Json 13.0.3 and "
                    "System.Text.Json 9.0.1 predate this format. Their [detached lists]"
                    "(csharp-example/checksum-examples.md#3-direct-references) show the unsigned "
                    "list bytes before anyone signs or logs evidence. No published package "
                    "uses the new style yet, so there is no real in-package example.")
    example("Project packages.sum", "packages.sum")
    folder = package_dir(ROOTS[1])
    example("Newtonsoft.Json 13.0.3 packages.sum", folder / "packages.sum")
    example("Newtonsoft.Json 13.0.3 detached files.sum", folder / "files.sum")
    sections.append("### Check a full ZIP extraction")
    sections.append("Extract Newtonsoft.Json 13.0.3 with `unzip`, copy the external `files.sum` "
                    "into the extracted directory and run this command there. The two spaces "
                    "between the digest and path produce the input format for `sha512sum`.")
    [command] = [line for line in (HERE / "verify.sh").read_text().splitlines()
                 if line.endswith("| sha512sum -c")]
    block(command + "\n", "sh")
    block("".join(results.splitlines(keepends=True)[-count:]))
    sections.append(f"All {count} entries passed. No files were missing.")
    sections.append("### Commons day file")
    sections.append("This example uses the latest UTC catalog creation date in "
                    "the project graph as its sample day. It combines releases from different days. "
                    "The [identifier inputs](csharp-example/checksum-examples.md#identifier-inputs) "
                    "are listed in data-row order.")
    sections.append("[`csharp-example/commons.txt`](csharp-example/commons.txt)")
    block((work / "commons.txt").read_bytes().decode("utf-8"))
    return (before + begin + "\n\n" + "\n\n".join(sections) + "\n\n" + end + after).encode()


def main():
    with tempfile.TemporaryDirectory(prefix="nuget-checksum-") as tmp:
        work = Path(tmp)
        graph, cache = restore(work)
        packages, inputs = generate(work, graph)
        result = run("bash", HERE / "verify.sh", cwd=work, stdout=subprocess.PIPE, text=True)
        print(result.stdout, end="")
        markdown = report(work, graph, packages, inputs, result.stdout)
        overview = readme(work, result.stdout, packages[ROOTS[1]]["count"], cache, packages)
        for path in [*work.glob("packages/*/*/*.sum"), work / "commons.txt", work / "packages.sum"]:
            dest = HERE / path.relative_to(work)
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, dest)
        (HERE / "checksum-examples.md").write_bytes(markdown)
        (HERE.parent / "README.md").write_bytes(overview)


if __name__ == "__main__":
    main()
