using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

record Options(bool Opc, bool Rename, bool Decode)
{
    public string Label => $"{(Opc ? "keep" : "drop")}-{(Rename ? "rename" : "keep")}-{(Decode ? "decode" : "keep")}";
}

record Packed(byte[] Archive, byte[] Files, byte[] Dependencies, int Tail, bool RelUpdated,
              long CompressedFiles, long CompressedDependencies);

static class ZipFormat
{
    public static Dictionary<string, byte[]> Read(byte[] bytes)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes));
        return Read(zip);
    }

    static Dictionary<string, byte[]> Read(ZipArchive zip)
    {
        var result = new Dictionary<string, byte[]>();
        foreach (var e in zip.Entries)
        {
            if (e.FullName.EndsWith('/')) continue;
            using var content = e.Open();
            using var buffer = new MemoryStream();
            content.CopyTo(buffer);
            result.Add(e.FullName, buffer.ToArray());
        }
        return result;
    }

    public static byte[] Files(string target, Dictionary<string, byte[]> entries) =>
        Checksums.List(entries.Keys.Where(k => k != "files.sum").Order(Checksums.ByBytes)
            .Select(k => Checksums.Facts($"{target}/{k}", entries[k])));

    static void CheckPath(string path, HashSet<string> seen)
    {
        if (path.Any(c => c < 32 || "<>:\"\\|?*".Contains(c)) ||
            path.Split('/').Any(s => s is "" or "." or ".." || s.EndsWith(' ') || s.EndsWith('.') ||
                Regex.IsMatch(s, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",
                              RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
            throw new InvalidDataException($"Nonportable archive path: {path}");
        var key = new string(path.Select(c => c is >= 'A' and <= 'Z' ? (char)(c + 32) : c).ToArray());
        if (!seen.Add(key)) throw new InvalidDataException($"Duplicate or ASCII case collision: {path}");
    }

    static byte[] RewriteRelationship(byte[] original, string spec, string lower, out bool updated)
    {
        // Preserve the author's XML encoding, whitespace and attribute order for these UTF-8 inputs.
        var xml = Encoding.UTF8.GetString(original);
        var changed = xml.Replace($"Target=\"/{spec}\"", $"Target=\"/{lower}\"", StringComparison.Ordinal);
        updated = xml != changed;
        var result = Encoding.UTF8.GetBytes(changed);
        var relationships = XElement.Load(new MemoryStream(result));
        if (!relationships.Elements().Any(e => (string?)e.Attribute("Target") == "/" + lower))
            throw new InvalidDataException($"Cannot update nuspec relationship for {spec}");
        return result;
    }

    public static Packed Pack(Package p, Options options, IReadOnlyDictionary<string, string> observations)
    {
        var output = new Dictionary<string, byte[]>();
        var seen = new HashSet<string>();
        CheckPath("files.sum", seen);
        CheckPath("dependencies.sum", seen);
        string lower = p.Nuspec.ToLowerInvariant();
        bool updated = false;
        foreach (var (path, data) in Read(p.Bytes))
        {
            if (path == ".signature.p7s") continue;
            if (!options.Opc && (path is "[Content_Types].xml" or "_rels/.rels" ||
                (path.StartsWith("package/services/metadata/core-properties/", StringComparison.Ordinal)
                 && path.EndsWith(".psmdcp", StringComparison.Ordinal)))) continue;
            string name = options.Rename && path == p.Nuspec ? lower : path;
            if (options.Decode && name.Contains('%'))
            {
                name = Uri.UnescapeDataString(name);
                if (name.Contains('%') || name.Count(c => c == '/') != path.Count(c => c == '/'))
                    throw new InvalidDataException($"Ambiguous percent escape in {p.Target}/{path}");
            }
            CheckPath(name, seen);
            output.Add(name, path == "_rels/.rels" && options.Rename
                ? RewriteRelationship(data, p.Nuspec, lower, out updated) : data);
        }
        byte[] Dependencies() => Checksums.List(p.Dependencies.Select(t => observations[t]));
        var dependencies = Dependencies();
        output.Add("dependencies.sum", dependencies);
        var files = Files(p.Target, output);
        using var buffer = new MemoryStream();
        int start;
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true, Encoding.UTF8))
        {
            void Add(string name, byte[] data)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var writer = entry.Open();
                writer.Write(data);
            }
            foreach (var name in output.Keys.Order(Checksums.ByBytes)) Add(name, output[name]);
            start = checked((int)buffer.Position);
            Add("files.sum", files);
        }
        var bytes = buffer.ToArray();
        // Use the same dependency observations for both passes. Rebuild the file
        // list from the finished archive so the second pass sees the extracted bytes.
        using var packed = new ZipArchive(new MemoryStream(bytes));
        var entries = Read(packed);
        if (!dependencies.AsSpan().SequenceEqual(Dependencies()) ||
            !dependencies.AsSpan().SequenceEqual(entries["dependencies.sum"]))
            throw new InvalidDataException($"dependencies.sum differs for {p.Target}");
        if (!files.AsSpan().SequenceEqual(Files(p.Target, entries)) ||
            !files.AsSpan().SequenceEqual(entries["files.sum"]))
            throw new InvalidDataException($"files.sum differs for {p.Target}");
        return new(bytes, files, dependencies, bytes.Length - start, updated,
                   packed.GetEntry("files.sum")!.CompressedLength,
                   packed.GetEntry("dependencies.sum")!.CompressedLength);
    }

    public static int U16(byte[] bytes, int pos) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(pos));
    public static int I32(byte[] bytes, int pos) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(pos));

    // Generated archives use classic ZIP, no comments or data descriptors.
    public static IEnumerable<int> CentralDirectory(byte[] bytes, int baseOffset)
    {
        int end = bytes.Length - 22;
        if (I32(bytes, end) != 0x06054b50 || U16(bytes, end + 8) == 65535)
            throw new InvalidDataException("Expected classic ZIP without a comment");
        int pos = I32(bytes, end + 16) - baseOffset;
        if (pos < 0 || pos + I32(bytes, end + 12) != end) throw new InvalidDataException("Bad directory extent");
        for (int n = U16(bytes, end + 10); n > 0; n--)
        {
            if (I32(bytes, pos) != 0x02014b50 || U16(bytes, pos + 10) is not (0 or 8) ||
                (U16(bytes, pos + 8) & 9) != 0)
                throw new InvalidDataException("Expected stored or deflated ZIP entry without a data descriptor");
            yield return pos;
            pos += 46 + U16(bytes, pos + 28) + U16(bytes, pos + 30) + U16(bytes, pos + 32);
        }
        if (pos != end) throw new InvalidDataException("Incomplete directory");
    }
}
