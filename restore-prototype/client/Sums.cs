using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

// Checksum lists and ZIP reading for the prototype client. A package target is "id version",
// lowercase, as in the nuget-checksum/v1 lines.
static class Sums
{
    public const string Header = "# nuget-checksum/v1\n";

    public static string Sha512(ReadOnlySpan<byte> b) => Convert.ToHexStringLower(SHA512.HashData(b));
    public static string Sha3(ReadOnlySpan<byte> b) => Convert.ToHexStringLower(SHA3_512.HashData(b));

    public record Fact(long Size, string? Sha3, string Sha512);

    // Parses lines of the form "<target>[/<path>] <kind>:<value>" into facts keyed by subject.
    public static Dictionary<string, Dictionary<string, string>> Lines(string text)
    {
        if (!text.StartsWith(Header, StringComparison.Ordinal) || !text.EndsWith('\n'))
            throw new InvalidDataException("Bad nuget-checksum/v1 header or ending");
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        // A list with no entries is the header alone.
        if (text.Length == Header.Length) return result;
        foreach (var line in text[Header.Length..^1].Split('\n'))
        {
            int space = line.LastIndexOf(' ');
            int colon = line.IndexOf(':', space + 1);
            if (space <= 0 || colon < 0) throw new InvalidDataException($"Bad line: {line}");
            var facts = result.TryGetValue(line[..space], out var f) ? f : result[line[..space]] = new();
            if (!facts.TryAdd(line[(space + 1)..colon], line[(colon + 1)..]))
                throw new InvalidDataException($"Repeated fact: {line}");
        }
        return result;
    }

    // The files.sum of a package: path -> fact.
    public static Dictionary<string, Fact> Files(string target, byte[] filesSum)
    {
        var result = new Dictionary<string, Fact>(StringComparer.Ordinal);
        foreach (var (subject, facts) in Lines(Encoding.UTF8.GetString(filesSum)))
        {
            if (!subject.StartsWith(target + "/", StringComparison.Ordinal))
                throw new InvalidDataException($"files.sum of {target} names {subject}");
            result.Add(subject[(target.Length + 1)..], new(long.Parse(facts["size"]), facts["sha3-512"], facts["sha512"]));
        }
        return result;
    }

    public static void Check(string target, string path, ReadOnlySpan<byte> data, Dictionary<string, Fact> files)
    {
        if (!files.TryGetValue(path, out var f)) throw new InvalidDataException($"No files.sum line for {target}/{path}");
        if (data.Length != f.Size || Sha512(data) != f.Sha512 || (f.Sha3 != null && Sha3(data) != f.Sha3))
            throw new InvalidDataException($"files.sum mismatch for {target}/{path}");
    }

    // Generates files.sum for an archive that doesn't carry one, with the rules the repack uses.
    public static byte[] Generate(string target, Dictionary<string, byte[]> entries)
    {
        var sb = new StringBuilder(Header);
        foreach (var name in entries.Keys.Where(k => k != "files.sum")
                     .OrderBy(k => Encoding.UTF8.GetBytes(k), ByteComparer.Instance))
        {
            var data = entries[name];
            sb.Append($"{target}/{name} size:{data.Length}\n{target}/{name} sha3-512:{Sha3(data)}\n{target}/{name} sha512:{Sha512(data)}\n");
        }
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    sealed class ByteComparer : IComparer<byte[]>
    {
        public static readonly ByteComparer Instance = new();
        public int Compare(byte[]? x, byte[]? y) => x.AsSpan().SequenceCompareTo(y);
    }

    public static Dictionary<string, byte[]> ReadAll(byte[] archive)
    {
        using var zip = new ZipArchive(new MemoryStream(archive, writable: false));
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var e in zip.Entries)
        {
            if (e.FullName.EndsWith('/')) continue;
            using var s = e.Open();
            var data = new byte[e.Length];
            s.ReadExactly(data);
            if (result.TryGetValue(e.FullName, out var old))
            {
                // Some published archives repeat a name with identical bytes.
                if (!old.AsSpan().SequenceEqual(data)) throw new InvalidDataException($"Conflicting entries {e.FullName}");
                continue;
            }
            result.Add(e.FullName, data);
        }
        return result;
    }
}

// The central directory of a classic ZIP, read from a suffix of the archive.
sealed record Entry(string Name, int Method, long Compressed, long Size, long Offset, uint Crc = 0);

static class Zip
{
    static int U16(ReadOnlySpan<byte> b, int p) => BinaryPrimitives.ReadUInt16LittleEndian(b[p..]);
    static long U32(ReadOnlySpan<byte> b, int p) => BinaryPrimitives.ReadUInt32LittleEndian(b[p..]);

    // Returns the directory offset and size from the end record in the final 22 bytes.
    public static (long Offset, long Size, int Count) End(ReadOnlySpan<byte> suffix)
    {
        var e = suffix[^22..];
        if (U32(e, 0) != 0x06054b50 || U16(e, 20) != 0) throw new InvalidDataException("Expected a ZIP end record with no comment");
        return (U32(e, 16), U32(e, 12), U16(e, 10));
    }

    // Checksum-style archives have no data descriptors. Published archives may, so allowDescriptors reads them too;
    // the directory has the sizes either way.
    public static Entry[] Directory(ReadOnlySpan<byte> suffix, long suffixStart, bool allowDescriptors = false)
    {
        var (offset, size, count) = End(suffix);
        int pos = checked((int)(offset - suffixStart));
        var entries = new Entry[count];
        for (int i = 0; i < count; i++)
        {
            if (U32(suffix, pos) != 0x02014b50 || (!allowDescriptors && (U16(suffix, pos + 8) & 8) != 0))
                throw new InvalidDataException("Bad central directory entry");
            int n = U16(suffix, pos + 28);
            entries[i] = new(Encoding.UTF8.GetString(suffix.Slice(pos + 46, n)), U16(suffix, pos + 10),
                             U32(suffix, pos + 20), U32(suffix, pos + 24), U32(suffix, pos + 42), (uint)U32(suffix, pos + 16));
            pos += 46 + n + U16(suffix, pos + 30) + U16(suffix, pos + 32);
        }
        if (pos != offset - suffixStart + size) throw new InvalidDataException("Incomplete directory");
        return entries;
    }

    // Extracts an entry whose local header and data are in bytes starting at bytesStart.
    public static byte[] Extract(Entry e, ReadOnlySpan<byte> bytes, long bytesStart)
    {
        int p = checked((int)(e.Offset - bytesStart));
        if (U32(bytes, p) != 0x04034b50) throw new InvalidDataException($"Bad local header for {e.Name}");
        int data = p + 30 + U16(bytes, p + 26) + U16(bytes, p + 28);
        var raw = bytes.Slice(data, checked((int)e.Compressed));
        if (e.Method == 0) return raw.ToArray();
        if (e.Method != 8) throw new InvalidDataException($"Unsupported method for {e.Name}");
        using var ms = new MemoryStream(raw.ToArray(), writable: false);
        using var d = new DeflateStream(ms, CompressionMode.Decompress);
        var result = new byte[e.Size];
        d.ReadExactly(result);
        return result;
    }
}
