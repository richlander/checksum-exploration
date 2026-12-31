"""Offline tests for the proposed checksum format."""
import csv
from graphlib import TopologicalSorter
import hashlib
from io import BytesIO
from pathlib import Path
import re
import sys
from tempfile import TemporaryDirectory
import warnings
from zipfile import ZipFile
import unittest

from generate import (DEPENDENCIES, FILES, HEADER, HERE, PROJECT, archive_contents, commons_lines,
                      digests, lower_bound, project_lines, read, serialize, shared_facts,
                      sized_target)
from global_packages import check_folder, path_index, path_key, read_entries


class ChecksumOrderTests(unittest.TestCase):
    def assert_order(self, lines, filename="packages.sum"):
        expected = "# nuget-checksum/v1\n" + "".join(line + "\n" for line in lines)
        # Interleave targets, reverse key order and repeat every fact.
        shuffled = lines[1::2][::-1] + lines[::2][::-1]
        result = serialize(shuffled + shuffled, filename=filename)
        self.assertEqual(result, expected.encode("utf-8"))

    def test_header_and_line_endings(self):
        self.assert_order([])
        for line in ("", "# extra", "x 1.0.0 size:0\r", "x 1.0.0 size:0\n"):
            with self.subTest(line=line), self.assertRaises(ValueError):
                serialize([line], filename="packages.sum")

    def test_package_version_before_files_and_next_version(self):
        # A whole-target comparison would put '-' before '/'.
        lines = []
        for target in ("a 10.0.0", "a 10.0.0-beta", "a 9.0.0", "a.b 1.0.0"):
            size, sha512, sha3 = sized_target(target, b"")
            lines.extend([size, sha3, sha512])
            lines.extend(reversed(digests(target + "/files.sum", b"")))
        self.assert_order(lines)

    def test_paths_and_extension_keys(self):
        lines = []
        for path in ("dir/a", "dir/a b", "dir/a/b", "dir/é"):
            target = "a 1.0.0/" + path
            size, sha512, sha3 = sized_target(target, b"")
            lines.extend([size, f"{target} a:x", f"{target} aa:x", sha3, sha512, f"{target} z:x"])
        self.assert_order(lines, "files.sum")

    def test_conflicting_values(self):
        for key in ("size", "extra"):
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, "Conflicting"):
                serialize([f"a 1.0.0 {key}:1", f"a 1.0.0 {key}:2"], filename="packages.sum")

    @staticmethod
    def complete(filename, name, data=b""):
        """Return the sorted lines of one complete entry."""
        if filename == FILES:
            lines = sized_target("a 1.0.0/" + name, data)
        else:
            target = name + " 1.0.0"
            lines = sized_target(target, data) + digests(target + "/files.sum", data)
            if filename == PROJECT:
                lines = project_lines(lines)
        return serialize(lines, filename=filename).decode().splitlines()[1:]

    @staticmethod
    def body(*entries):
        return HEADER + "".join(line + "\n" for entry in entries for line in entry).encode()

    def test_reader_and_writer_rules(self):
        for filename in (PROJECT, DEPENDENCIES, FILES):
            first, second = self.complete(filename, "x"), self.complete(filename, "y", b"1")
            written = self.body(first, second)
            with self.subTest(filename=filename):
                self.assertEqual(read(written, filename=filename), written)
                self.assertEqual(read(HEADER, filename=filename), HEADER)
                # A "take both" merge leaves both sides of a conflict hunk in the file.
                for merged in (self.body(second, first), self.body(first, first, second),
                               self.body(first, second, first, second),
                               self.body(first[::-1], second)):
                    if filename == PROJECT:
                        self.assertEqual(read(merged, filename=filename), written)
                    else:
                        with self.assertRaisesRegex(ValueError, "must be sorted"):
                            read(merged, filename=filename)
                with self.assertRaisesRegex(ValueError, "Conflicting"):
                    read(self.body(first, [first[0].replace("size:0", "size:3")], second),
                         filename=filename)
                for data in (written[1:], written[:-1], written + b"\n", b""):
                    with self.assertRaises(ValueError):
                        read(data, filename=filename)
        with self.assertRaises(ValueError):
            serialize([], filename="other.sum")

    def test_reader_requires_complete_entries(self):
        for filename, count in ((PROJECT, 3), (DEPENDENCIES, 5), (FILES, 3)):
            first, second = self.complete(filename, "x"), self.complete(filename, "y", b"1")
            self.assertEqual(len(first), count)
            for missing in range(count):
                partial = first[:missing] + first[missing + 1:]
                with self.subTest(filename=filename, missing=first[missing]), \
                        self.assertRaisesRegex(ValueError, "Incomplete entry|Missing size"):
                    read(self.body(partial, second), filename=filename)
        with self.assertRaisesRegex(ValueError, "unexpected facts"):
            read(self.body(self.complete(DEPENDENCIES, "x")), filename=PROJECT)

    def test_unavailable_dependency_can_be_omitted_as_a_unit(self):
        # Remove one sibling's entire entry from the complete example, then
        # put just one of its facts back. Only the first form is valid.
        path = HERE / "packages/system.text.json/9.0.1" / DEPENDENCIES
        lines = path.read_bytes().splitlines(keepends=True)
        sibling = b"system.io.pipelines 9.0.1"
        omitted = [line for line in lines if line.startswith(sibling)]
        self.assertEqual(len(omitted), 5)
        subset = b"".join(line for line in lines if line not in omitted)
        self.assertEqual(read(subset, filename=DEPENDENCIES), subset)
        with self.assertRaisesRegex(ValueError, "Incomplete entry"):
            read(b"".join(line for line in lines if line not in omitted[1:]), filename=DEPENDENCIES)

    def test_readme_scrambled_file_paths(self):
        raw = (HERE.parent / "README.md").read_bytes()
        section = raw.split(b"### Ordering file paths and keys", 1)[1].split(b"### Invalid", 1)[0]
        scrambled, expected = re.findall(rb"```text\n(.*?)```", section, re.S)
        with self.assertRaisesRegex(ValueError, "must be sorted"):
            read(scrambled, filename=FILES)
        self.assertEqual(read(expected, filename=FILES), expected)
        self.assertEqual(expected.splitlines()[1:], list(reversed(scrambled.splitlines()[1:])))
        self.assertIn(b"/docs/A file size:", expected.splitlines()[1])
        self.assertIn(b"/docs/A file.md size:", expected.splitlines()[4])

    def test_inclusive_lower_bounds(self):
        for text in ("1.2.3", "[1.2.3]", "[1.2.3, 2.0.0)", "[1.2.3,)"):
            self.assertEqual(lower_bound(text), "1.2.3")
        for text in ("(1.2.3,)", "(1.2.3, 2.0.0]", "(,2.0.0]", "[,2.0.0]", ""):
            with self.subTest(text=text), self.assertRaisesRegex(ValueError, "No inclusive lower bound"):
                lower_bound(text)

    def test_files_that_share_a_fact_must_agree(self):
        stored = {str(path.relative_to(HERE)): path.read_bytes()
                  for path in [HERE / PROJECT, *(HERE / "packages").glob("*/*/" + DEPENDENCIES)]}
        self.assertEqual(len(stored), 3)
        shared = shared_facts(stored)
        # Two restored packages are also dependencies of System.Text.Json in these examples.
        self.assertEqual(sorted(shared), sorted(
            (target + suffix, key)
            for target in ("system.io.pipelines 9.0.1", "system.text.encodings.web 9.0.1")
            for suffix, key in (("", "size"), ("", "sha512"), ("/files.sum", "sha512"))))
        self.assertTrue(all(PROJECT in files and len(files) == 2 for files in shared.values()))
        files = {"x/" + DEPENDENCIES: self.body(self.complete(DEPENDENCIES, "a")),
                 "y/" + DEPENDENCIES: self.body(self.complete(DEPENDENCIES, "a", b"1"))}
        with self.assertRaisesRegex(ValueError, "disagree on a 1.0.0 size"):
            shared_facts(files)

    def test_size_rules(self):
        for filename, target in ((PROJECT, "a 1.0.0"), (DEPENDENCIES, "a 1.0.0"),
                                 (FILES, "a 1.0.0/x")):
            with self.subTest(filename=filename), self.assertRaisesRegex(ValueError, "Missing size"):
                serialize(digests(target, b""), filename=filename)
        for filename in (PROJECT, DEPENDENCIES):
            with self.subTest(filename=filename), self.assertRaisesRegex(ValueError, "Unexpected size"):
                serialize(sized_target("a 1.0.0/files.sum", b""), filename=filename)

    def test_value_limits(self):
        self.assert_order(["a 1.0.0 size:0", "b 1.0.0 size:9223372036854775807"])
        for value in ("-1", "+1", "01", "00", "1.0", "9223372036854775808"):
            with self.subTest(size=value), self.assertRaisesRegex(ValueError, "Invalid size"):
                serialize([f"a 1.0.0 size:{value}"], filename="packages.sum")
        for key in ("sha512", "sha3-512"):
            for value in ("A" * 128, "0" * 127, "0" * 129):
                with self.subTest(key=key, value=value), self.assertRaisesRegex(ValueError, "Invalid digest"):
                    serialize([f"a 1.0.0/x {key}:{value}"], filename="packages.sum")

    def test_commons_lines_replace_the_id_and_keep_the_fact_order(self):
        target = "a 1.0.0"
        facts = sized_target(target, b"") + [f"{target}/files.sum sha3-512:{'1' * 128}",
                                             f"{target}/files.sum sha512:{'2' * 128}"]
        _, lines, _ = commons_lines(target, reversed(facts))
        name = b"sha512:" + hashlib.sha512(b"a").hexdigest().encode()
        self.assertEqual([line.rsplit(b" ", 1)[0] for line in lines],
                         [name + b" 1.0.0"] * 3 + [name + b" 1.0.0/files.sum"] * 2)
        self.assertEqual([line.rsplit(b" ", 1)[1].partition(b":")[0] for line in lines],
                         [b"size", b"sha3-512", b"sha512", b"sha3-512", b"sha512"])
        raw = (HERE / "commons.txt").read_bytes()
        self.assertTrue(raw.startswith(b"# nuget-commons-day/v1\n"))
        self.assertTrue(raw.endswith(b"\n"))
        self.assertNotIn(b"\r", raw)
        rows = raw.splitlines()[1:]
        self.assertEqual(len(rows) % 5, 0)
        for line in rows:
            self.assertRegex(line, rb"^sha512:[0-9a-f]{128} [0-9a-z.+-]+(/files\.sum)? "
                                   rb"(size:[0-9]+|sha512:[0-9a-f]{128}|sha3-512:[0-9a-f]{128})$")
        # The day file is packages.sum with hashed IDs, in field order rather than line order.
        project = (HERE / PROJECT).read_text().splitlines()[1:]
        ids = {line.split()[0] for line in project}
        hashed = {"sha512:" + hashlib.sha512(i.encode()).hexdigest(): i for i in ids}
        restored = {(hashed[line.split()[0].decode()] + " " + line.decode().split(" ", 1)[1])
                    for line in rows}
        self.assertLessEqual(set(project), restored)

    def test_archive_contents_lists_a_repeated_name_once_when_the_bytes_match(self):
        def archive(*contents):
            buffer = BytesIO()
            with ZipFile(buffer, "w") as z, warnings.catch_warnings():
                warnings.simplefilter("ignore")
                for content in contents:
                    z.writestr("icon.png", content)
            return ZipFile(buffer)
        with archive(b"x") as once, archive(b"x", b"x") as twice:
            self.assertEqual(archive_contents(twice, "a 1.0.0"), archive_contents(once, "a 1.0.0"))
        with archive(b"x", b"y") as differing, self.assertRaisesRegex(ValueError, "Conflicting values"):
            archive_contents(differing, "a 1.0.0")

    def test_examples_round_trip(self):
        for path in [HERE / "packages.sum", *(HERE / "packages").glob("*/*/*.sum")]:
            raw = path.read_bytes()
            lines = raw.decode("utf-8").splitlines()[1:]
            self.assertEqual(serialize(reversed(lines), filename=path.name), raw, str(path))
            self.assertEqual(read(raw, filename=path.name), raw, str(path))

    def test_in_package_file_names(self):
        stored = sorted({path.name for path in (HERE / "packages").glob("*/*/*")})
        self.assertEqual(stored, [DEPENDENCIES, FILES])
        self.assertEqual(len(list((HERE / "packages").glob("*/*/" + DEPENDENCIES))), 2)

    def test_contents_references(self):
        for path in [HERE / PROJECT, *(HERE / "packages").glob("*/*/" + DEPENDENCIES)]:
            checks = 0
            for line in path.read_bytes().splitlines()[1:]:
                target, fact = line.rsplit(b" ", 1)
                if not target.endswith(b"/files.sum"):
                    continue
                relative = target.replace(b" ", b"/", 1).decode()
                data = (HERE / "packages" / relative).read_bytes()
                key, value = fact.split(b":")
                digest = {b"sha512": hashlib.sha512, b"sha3-512": hashlib.sha3_512}[key]
                self.assertEqual(value, digest(data).hexdigest().encode())
                checks += 1
            # This example client computed the list for every resolved package.
            per_package = 1 if path.parent == HERE else 2
            self.assertEqual(checks, per_package * path.read_bytes().count(b" size:"))

    def test_readme_ordering_case(self):
        readme = (HERE.parent / "README.md").read_bytes()
        scrambled, expected = re.findall(
            rb"### (?:Scrambled input|Expected result)\n\n```text\n(.*?)```", readme, re.S)
        lines = scrambled.decode().splitlines()
        self.assertEqual(len(set(lines)), len(lines) - 1)
        self.assertEqual(serialize(lines, filename=PROJECT), expected)
        body = HEADER + scrambled
        self.assertEqual(read(body, filename=PROJECT), expected)
        for filename in (DEPENDENCIES, FILES):
            with self.subTest(filename=filename), self.assertRaises(ValueError):
                read(body, filename=filename)

    def check_blocks(self, path, count):
        markdown = path.read_bytes()
        examples = re.findall(rb"^\[`([^`]+)`\]\([^)]+\)\n\n```text\n(.*?)```\n",
                              markdown, re.S | re.M)
        self.assertEqual(len(examples), count)
        for name, block in examples:
            self.assertEqual(block, (path.parent / name.decode()).read_bytes(), name)

    def test_embedded_files(self):
        self.check_blocks(HERE.parent / "README.md", 5)
        self.check_blocks(HERE / "checksum-examples.md", 8)


class FileListTests(unittest.TestCase):
    def test_paths_are_preserved(self):
        paths = ["lib/Name%2BPart", "lib/Name+Part", "lib/É", "lib/é", "lib/e\u0301"]
        with ZipFile(BytesIO(), "w") as archive:
            for path in ["lib/", *paths, FILES, DEPENDENCIES]:
                archive.writestr(path, b"")
            output = archive_contents(archive, "pkg 1.0.0")
        names = [line.rsplit(" ", 1)[0].split("/", 1)[1]
                 for line in output.decode().splitlines() if " size:" in line]
        self.assertEqual(names, sorted(paths + [DEPENDENCIES]))
        self.assertNotEqual(path_key("Straße"), path_key("STRASSE"))

    def test_readme_case_collision(self):
        readme = (HERE.parent / "README.md").read_text()
        block = readme.split("### Invalid files.sum", 1)[1].split("```text\n", 1)[1].split("```", 1)[0]
        with self.assertRaisesRegex(ValueError, "ASCII case collision"):
            serialize(block.splitlines()[1:], filename="files.sum")

    def test_lookup_with_different_case(self):
        package = HERE / "packages/newtonsoft.json/13.0.3"
        entries = read_entries(package / "files.sum", "newtonsoft.json 13.0.3")
        index = path_index(entries)
        self.assertEqual(index[path_key("newtonsoft.json.nuspec")], "Newtonsoft.Json.nuspec")
        self.assertNotIn(path_key(".nupkg.metadata"), index)

    def test_required_project_lines(self):
        target = "a 1.0.0"
        facts = sized_target(target, b"") + digests(target + "/files.sum", b"")
        self.assertEqual(project_lines(facts), facts[:2] + [facts[3]])
        lines = (HERE / PROJECT).read_text().splitlines()[1:]
        self.assertEqual(len(lines) % 3, 0)
        for size, package, contents in zip(lines[::3], lines[1::3], lines[2::3]):
            target = size.rsplit(" ", 1)[0]
            self.assertRegex(size, " size:[0-9]+$")
            self.assertTrue(package.startswith(target + " sha512:"))
            self.assertTrue(contents.startswith(target + "/files.sum sha512:"))

    @unittest.skipUnless(sys.platform == "linux", "uses Linux checksum tools and case-sensitive paths")
    def test_partial_folder(self):
        with TemporaryDirectory() as tmp:
            folder = Path(tmp) / "cache"
            folder.mkdir()
            (folder / "lower").write_bytes(b"one")
            (folder / "other").write_bytes(b"local")
            lines = sized_target("a 1.0.0/LOWER", b"one") + sized_target("a 1.0.0/absent", b"")
            manifest = Path(tmp) / "files.sum"
            manifest.write_bytes(serialize(lines, filename="files.sum"))
            rows, extras, status = check_folder(manifest, "a 1.0.0", folder)
            self.assertEqual(rows, [("2–4", "LOWER", "lower"), ("5–7", "absent", None)])
            self.assertEqual(extras, ["other"])
            self.assertEqual(status, 1)
            for data, error in [(b"two", "SHA3-512 mismatch"), (b"three", "Size mismatch")]:
                (folder / "lower").write_bytes(data)
                with self.assertRaisesRegex(ValueError, error):
                    check_folder(manifest, "a 1.0.0", folder)

    def test_worked_example_accounts_for_each_line(self):
        readme = (HERE.parent / "README.md").read_text()
        example = readme.split("## Global packages folder\n", 1)[1].split("## Complete examples", 1)[0]
        for target in ("newtonsoft.json 13.0.3", "system.text.json 9.0.1"):
            path = HERE / "packages" / Path(*target.split()) / "files.sum"
            entries = read_entries(path, target)
            expected = {(str(f["size"][0]), str(f["sha512"][0]), name) for name, f in entries.items()}
            section = example.split("/".join(target.split()) + "/files.sum)", 1)[1].split("### ", 1)[0]
            rows = re.findall(r"^\| (\d+)–(\d+) \| `([^`]+)` \|", section, re.M)
            self.assertCountEqual(rows, expected)


class RepackTests(unittest.TestCase):
    def test_archive_comparison(self):
        root = HERE.parent
        with (root / "repack/measure/results.tsv").open(encoding="utf-8", newline="") as f:
            samples = list(csv.DictReader(f, delimiter="\t"))
        folder = root / "repacked/keep-rename-decode"
        report = (root / "repacked/REPORT.md").read_text()
        inputs = {line.rsplit(" ", 1)[0] for line in (HERE / PROJECT).read_text().splitlines()
                  if " size:" in line}
        self.assertEqual({r["package"] for r in samples}, inputs)
        environments = {(r["environment"], r["architecture"], r["runtime"]) for r in samples}
        self.assertEqual(len(environments), 39)
        for target in inputs:
            path = folder / "packages" / target.replace(" ", "/") / FILES
            expected = hashlib.sha512(path.read_bytes()).hexdigest()
            rows = [r for r in samples if r["package"] == target]
            measured = {(r["environment"], r["architecture"], r["runtime"]) for r in rows}
            self.assertEqual(measured, environments)
            self.assertEqual(len(rows), len(measured))
            self.assertEqual({r["files_sum_sha512"] for r in rows}, {expected})
            for version in ("8.0.28", "9.0.14", "10.0.8", "11.0.0"):
                for host, arch in (("macOS27.3.1", "Arm64"), ("ubuntu26.04-QEMU", "Arm64"),
                                   ("ubuntu26.04", "X64")):
                    self.assertIn((host, arch, version), measured)
            # Check the reported grouping against digests, independently of lengths.
            for field in ("archive_sha512", "payloads_sha512"):
                self.assertEqual(len({r[field] for r in rows}), 3)
                for r in rows:
                    self.assertRegex(r[field], r"^[a-f0-9]{128}$")
            sizes = []
            for versions in (("8",), ("9",), ("10", "11")):
                [(size, _, _)] = {(r["archive_bytes"], r["archive_sha512"], r["payloads_sha512"])
                                  for r in rows if r["runtime"].split(".")[0] in versions}
                sizes.append(size)
            self.assertIn(f"| {target} | " + " | ".join(sizes) + " | 3 | 39/39 |", report)

    def test_matrix(self):
        root = HERE.parent / "repacked"
        report = (root / "REPORT.md").read_text()
        variants = {f"{opc}-{spec}-{percent}"
                    for opc in ("keep", "drop") for spec in ("keep", "rename")
                    for percent in ("keep", "decode")}
        self.assertEqual({p.name for p in root.iterdir() if p.is_dir()}, variants)
        for variant in sorted(variants):
            with self.subTest(variant=variant):
                self.check_variant(root / variant, report)

    def test_suffix_measurements(self):
        report = (HERE.parent / "repacked/REPORT.md").read_text()
        variants = re.findall(r"^\| \[(.*?)\]\([^)]+/packages.sum\) \| (\d+) \| (\d+)/(\d+) \| (\d+) \|", report, re.M)
        self.assertEqual(len(variants), 8)
        all_tails = []
        for name, pairs, hits, total, largest in variants:
            section = report.split("## " + name + "\n", 1)[1].split("\n## ", 1)[0]
            tails = [(int(columns[6]), columns[1].strip(), name)
                     for line in section.splitlines() if line.startswith("| ")
                     for columns in [line.split("|")] if columns[6].strip().isdigit()]
            self.assertEqual(len(tails), 98)
            self.assertEqual(int(pairs), int(total))
            self.assertEqual(int(total), len(tails))
            self.assertEqual(int(hits), sum(tail <= 65536 for tail, _, _ in tails))
            self.assertEqual(int(largest), max(tail for tail, _, _ in tails))
            all_tails.extend(tails)
        largest = max(tail for tail, _, _ in all_tails)
        hits = 98 - len({package for tail, package, _ in all_tails if tail > 65536})
        self.assertIn(f"**{hits} of 98 packages**", report)
        self.assertTrue(any(f"**{largest} bytes** for `{package}` in `{name}`" in report
                            for tail, package, name in all_tails if tail == largest))

    def test_suffix_resolution(self):
        root = HERE.parent / "repacked"
        report = (root / "REPORT.md").read_text()
        section = report.split("## Suffix-only project resolution\n", 1)[1].split("\n## ", 1)[0]
        rows = re.findall(r"^\| ([a-z-]+) \| (\d+) \| (\d+) \| (\d+) \| ([\d.]+)% \|", section, re.M)
        self.assertEqual(len(rows), 8)
        self.assertEqual({r[0] for r in rows}, {p.name for p in root.iterdir() if p.is_dir()})
        for variant, requests, fetched, total, percent in rows:
            project = (root / variant / PROJECT).read_text()
            sizes = [int(n) for n in re.findall(r" size:(\d+)$", project, re.M)]
            self.assertEqual(len(sizes), 4)
            self.assertGreater(min(sizes), 65536)
            self.assertEqual(int(requests), len(sizes))
            self.assertEqual(int(fetched), 65536 * len(sizes))
            self.assertEqual(int(total), sum(sizes))
            self.assertEqual(percent, f"{100 * int(fetched) / sum(sizes):.2f}")

    def check_packing_order(self, report, project, lists):
        def targets(data):
            return {line.rsplit(" ", 1)[0] for line in data.decode().splitlines() if " size:" in line}

        # Derive the graph independently from the archived observations.
        deps = {" ".join(Path(path).parts[-3:-1]): targets(raw)
                for path, raw in lists.items() if path != PROJECT}
        graph = TopologicalSorter(deps)
        graph.prepare()
        inputs = targets(project)
        # With the other 94 digests already known, only two edges impose an order.
        self.assertEqual({(p, d) for p in inputs for d in deps[p] & inputs}, {
            ("system.text.json 9.0.1", "system.io.pipelines 9.0.1"),
            ("system.text.json 9.0.1", "system.text.encodings.web 9.0.1"),
        })
        rows = re.findall(r"^\| (\d+) \| (\d+) \| ([^|]+) \| ([^|]*) \|$", report, re.M)
        self.assertEqual(len(rows), 17)
        previous = None
        for index, (number, width, package, roots) in enumerate(rows, 1):
            ready = graph.get_ready()
            self.assertEqual((int(number), int(width)), (index, len(ready)))
            self.assertEqual(roots, ", ".join(sorted(inputs.intersection(ready))))
            self.assertIn(package, ready)
            if previous:
                self.assertIn(previous, deps[package])
            previous = package
            graph.done(*ready)
        self.assertFalse(graph.is_active())

    def check_variant(self, folder, report):
        opc, spec, percent = folder.name.split("-")
        project = (folder / PROJECT).read_bytes()
        self.assertEqual(read(project, filename=PROJECT), project)
        self.assertEqual(project.count(b" size:"), 4)
        lists = {PROJECT: project}
        counts = [0, 0, 0]
        sizes = {}
        for path in (folder / "packages").glob("*/*/" + FILES):
            target = " ".join(path.parts[-3:-1])
            data = path.read_bytes()
            self.assertEqual(read(data, filename=FILES), data)
            entries = read_entries(path, target)
            self.assertNotIn(".signature.p7s", entries)
            self.assertNotIn(FILES, entries)
            self.assertIn(DEPENDENCIES, entries)
            self.assertEqual("[Content_Types].xml" in entries, opc == "keep")
            self.assertEqual("_rels/.rels" in entries, opc == "keep")
            self.assertEqual(sum(p.endswith(".psmdcp") for p in entries), int(opc == "keep"))
            [nuspec] = [p for p in entries if p.endswith(".nuspec")]
            self.assertEqual(nuspec == nuspec.lower(), spec == "rename")
            counts[0] += any("%" in p for p in entries)
            counts[1] += sum("%" in p for p in entries)
            deps = path.with_name(DEPENDENCIES)
            lists[str(deps)] = raw = deps.read_bytes()
            counts[2] += raw.count(b" size:")
            self.assertEqual(entries[DEPENDENCIES]["size"][1], str(len(raw)))
            for key, digest in (("sha512", hashlib.sha512), ("sha3-512", hashlib.sha3_512)):
                self.assertEqual(entries[DEPENDENCIES][key][1], digest(raw).hexdigest())
            sizes[target] = len(data), len(raw)
        self.assertEqual(len(sizes), 98)
        self.assertEqual(counts, [43, 87, 569] if percent == "keep" else [0, 0, 569])
        self.check_packing_order(report, project, lists)
        shared_facts(lists)
        observed = set()
        for data in lists.values():
            for line in data.decode().splitlines()[1:]:
                target, fact = line.rsplit(" ", 1)
                if not target.endswith("/files.sum"):
                    continue
                package = target.split("/")[0]
                raw = (folder / "packages" / target.replace(" ", "/", 1)).read_bytes()
                key, value = fact.split(":")
                digest = {"sha512": hashlib.sha512, "sha3-512": hashlib.sha3_512}[key]
                self.assertEqual(value, digest(raw).hexdigest())
                observed.add(package)
        self.assertEqual(observed, set(sizes))
        section = report.split("## " + folder.name + "\n", 1)[1].split("\n## ", 1)[0]
        rows = re.findall(
            r"^\| ([^|]+) \| \d+ \| (\d+) \| "
            r"\[(\d+)\]\([^)]+\) / (\d+) \| \[(\d+)\]\([^)]+\) / (\d+) \| (\d+) \|",
            section, re.M)
        self.assertEqual(len(rows), len(sizes))
        self.assertEqual({t: (int(f), int(d)) for t, _, f, _, d, _, _ in rows}, sizes)
        for target, size, _, files_zip, _, deps_zip, tail in rows:
            self.assertTrue(any(f"{target} size:{size}\n".encode() in raw for raw in lists.values()))
            # Both checksum payloads follow the nuspec and precede the directory.
            self.assertGreater(min(int(files_zip), int(deps_zip)), 0)
            self.assertTrue(int(files_zip) + int(deps_zip) < int(tail) <= int(size))


if __name__ == "__main__":
    unittest.main()
