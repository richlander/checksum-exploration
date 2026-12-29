"""Offline tests for the proposed checksum format."""
import hashlib
from io import BytesIO
from pathlib import Path
import re
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile
import unittest

from generate import (HERE, archive_contents, commons_row, digests, project_lines,
                      serialize, sized_target)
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

    def test_size_rules(self):
        for filename, target in (("packages.sum", "a 1.0.0"), ("files.sum", "a 1.0.0/x")):
            with self.subTest(filename=filename), self.assertRaisesRegex(ValueError, "Missing size"):
                serialize(digests(target, b""), filename=filename)
        with self.assertRaisesRegex(ValueError, "Unexpected size"):
            serialize(sized_target("a 1.0.0/files.sum", b""), filename="packages.sum")

    def test_value_limits(self):
        self.assert_order(["a 1.0.0 size:0", "b 1.0.0 size:9223372036854775807"])
        for value in ("-1", "+1", "01", "00", "1.0", "9223372036854775808"):
            with self.subTest(size=value), self.assertRaisesRegex(ValueError, "Invalid size"):
                serialize([f"a 1.0.0 size:{value}"], filename="packages.sum")
        for key in ("sha512", "sha3-512"):
            for value in ("A" * 128, "0" * 127, "0" * 129):
                with self.subTest(key=key, value=value), self.assertRaisesRegex(ValueError, "Invalid digest"):
                    serialize([f"a 1.0.0/x {key}:{value}"], filename="packages.sum")

    def test_commons_fields_and_whole_rows(self):
        target = "a 1.0.0"
        facts = sized_target(target, b"")
        row, _, _ = commons_row(target, reversed(facts))
        fields = row.split()[2:]
        self.assertEqual([f.partition(b":")[0] for f in fields], [b"size", b"sha512", b"sha3-512"])
        raw = (HERE / "commons.txt").read_bytes()
        self.assertTrue(raw.endswith(b"\n"))
        self.assertNotIn(b"\r", raw)
        header, *rows = raw.splitlines()
        self.assertEqual(header, f"nuget-commons-day/v1 5 5 2025-01-14 {len(rows)}".encode())
        self.assertEqual(rows, sorted(set(rows)))
        for row in rows:
            self.assertRegex(row, rb"^[0-9a-f]{128} [0-9a-f]{128} size:[0-9]+ "
                                  rb"sha512:[0-9a-f]{128} sha3-512:[0-9a-f]{128}$")

    def test_examples_round_trip(self):
        for path in [HERE / "packages.sum", *(HERE / "packages").glob("*/*/*.sum")]:
            raw = path.read_bytes()
            lines = raw.decode("utf-8").splitlines()[1:]
            self.assertEqual(serialize(reversed(lines), filename=path.name), raw, str(path))

    def test_contents_references(self):
        for path in [HERE / "packages.sum", *(HERE / "packages").glob("*/*/packages.sum")]:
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
        self.assertEqual(serialize(lines, filename="packages.sum"), expected)

    def check_blocks(self, path, count):
        markdown = path.read_bytes()
        examples = re.findall(rb"^\[`([^`]+)`\]\([^)]+\)\n\n```text\n(.*?)```\n",
                              markdown, re.S | re.M)
        self.assertEqual(len(examples), count)
        for name, block in examples:
            self.assertEqual(block, (path.parent / name.decode()).read_bytes(), name)

    def test_embedded_files(self):
        self.check_blocks(HERE.parent / "README.md", 4)
        self.check_blocks(HERE / "checksum-examples.md", 8)


class FileListTests(unittest.TestCase):
    def test_paths_are_preserved(self):
        paths = ["lib/Name%2BPart", "lib/Name+Part", "lib/É", "lib/é", "lib/e\u0301"]
        with ZipFile(BytesIO(), "w") as archive:
            for path in ["lib/", *paths, "files.sum", "packages.sum"]:
                archive.writestr(path, b"")
            output = archive_contents(archive, "pkg 1.0.0")
        names = [line.rsplit(" ", 1)[0].split("/", 1)[1]
                 for line in output.decode().splitlines() if " size:" in line]
        self.assertEqual(names, sorted(paths + ["packages.sum"]))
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

    def test_optional_project_reference(self):
        target = "a 1.0.0"
        facts = sized_target(target, b"") + digests(target + "/files.sum", b"")
        self.assertEqual(list(project_lines(facts, has_contents=False)), facts[:2])
        self.assertEqual(list(project_lines(facts, has_contents=True)), facts[:2] + [facts[3]])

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


if __name__ == "__main__":
    unittest.main()
