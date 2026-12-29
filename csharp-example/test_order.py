"""Offline tests for the proposed checksum format."""
import hashlib
import re
import unittest

from generate import HERE, commons_row, digests, serialize, sized_target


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
            expected = 1 if path.parent == HERE else 2
            self.assertEqual(checks, expected * path.read_bytes().count(b" size:"))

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


if __name__ == "__main__":
    unittest.main()
