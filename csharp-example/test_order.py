"""Offline tests for the proposed checksum format."""
import re
import unittest

from generate import HERE, commons_row, digests, serialize, sized_target


class ChecksumOrderTests(unittest.TestCase):
    def assert_order(self, lines, filename="packages.sum"):
        expected = "# nuget-checksum-v1\n" + "".join(line + "\n" for line in lines)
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
            lines.extend(sized_target(target, b""))
            lines.extend(digests(target + "/files.sum", b""))
        self.assert_order(lines)

    def test_paths_and_extension_keys(self):
        lines = []
        for path in ("dir/a", "dir/a b", "dir/a/b", "dir/é"):
            target = "a 1.0.0/" + path
            lines.extend(sized_target(target, b""))
            lines.extend(f"{target} {key}:x" for key in ("a", "aa", "z"))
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

    def test_commons_fields_and_whole_rows(self):
        target = "a 1.0.0"
        facts = sized_target(target, b"")
        row, _, _ = commons_row(target, reversed(facts))
        fields = row.split()[2:]
        self.assertEqual([f.partition(b":")[0] for f in fields], [b"size", b"sha512", b"sha3-512"])
        rows = (HERE / "commons.txt").read_bytes().splitlines()
        self.assertEqual(rows, sorted(rows))
        for row in rows:
            self.assertRegex(row, rb"^[0-9a-f]{128} [0-9a-f]{128} size:[0-9]+ "
                                  rb"sha512:[0-9a-f]{128} sha3-512:[0-9a-f]{128}$")

    def test_examples_round_trip(self):
        for path in [HERE / "packages.sum", *(HERE / "packages").glob("*/*/*.sum")]:
            raw = path.read_bytes()
            lines = raw.decode("utf-8").splitlines()[1:]
            self.assertEqual(serialize(reversed(lines), filename=path.name), raw, str(path))
        markdown = (HERE / "checksum-examples.md").read_bytes()
        examples = re.findall(rb"^\[`([^`]+)`\]\([^)]+\)\n\n```text\n(.*?)```\n",
                              markdown, re.S | re.M)
        self.assertEqual(len(examples), 8)
        for name, block in examples:
            self.assertEqual(block, (HERE / name.decode()).read_bytes(), name)


if __name__ == "__main__":
    unittest.main()
