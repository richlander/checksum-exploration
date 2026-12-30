using System.Security.Cryptography;
using System.Text;

static class Checksums
{
    public const string Header = "# nuget-checksum/v1\n";
    public static string Sha(byte[] bytes) => Convert.ToHexString(SHA512.HashData(bytes)).ToLowerInvariant();
    public static string Sha3(byte[] bytes)
    {
        if (SHA3_512.IsSupported)
            return Convert.ToHexString(SHA3_512.HashData(bytes)).ToLowerInvariant();

        // Some macOS runtimes lack SHA3. Use the same OpenSSL check as verify.sh.
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "openssl", "dgst -sha3-512 -binary")
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true
        })!;
        process.StandardInput.BaseStream.Write(bytes);
        process.StandardInput.Close();
        byte[] hash = new byte[64];
        process.StandardOutput.BaseStream.ReadExactly(hash);
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidDataException("OpenSSL SHA3-512 failed");
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string Facts(string target, byte[] bytes, bool size = true, bool both = true) =>
        (size ? $"{target} size:{bytes.Length}\n" : "") +
        (both ? $"{target} sha3-512:{Sha3(bytes)}\n" : "") +
        $"{target} sha512:{Sha(bytes)}\n";

    public static string PackageFacts(string target, byte[] archive, byte[] files, bool both) =>
        Facts(target, archive, both: both) + Facts(target + "/files.sum", files, false, both);

    public static byte[] List(IEnumerable<string> entries) =>
        Encoding.UTF8.GetBytes(Header + string.Concat(entries));

    public static readonly IComparer<string> ByBytes = Comparer<string>.Create((x, y) =>
        Encoding.UTF8.GetBytes(x).AsSpan().SequenceCompareTo(Encoding.UTF8.GetBytes(y)));

    // IDs and versions are ASCII. The space sorts before every legal ID character.
    public static Dictionary<string, string> ReadProject(string path)
    {
        var text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(path));
        if (!text.StartsWith(Header, StringComparison.Ordinal) || !text.EndsWith('\n') || text.Contains('\r'))
            throw new InvalidDataException("Bad packages.sum header or line endings");
        var lines = new Dictionary<string, string>();
        foreach (var line in text.Split('\n')[1..^1])
        {
            int colon = line.LastIndexOf(':');
            if (colon <= 0 || (!lines.TryAdd(line[..colon], line[(colon + 1)..]) &&
                               lines[line[..colon]] != line[(colon + 1)..]))
                throw new InvalidDataException($"Bad or conflicting fact in {path}: {line}");
        }
        var targets = new Dictionary<string, string>();
        foreach (var key in lines.Keys.Where(k => k.EndsWith(" size", StringComparison.Ordinal)))
        {
            string t = key[..^5];
            var pair = t.Split(' ');
            if (pair.Length != 2 || Package.Identity(pair[0], pair[1]) != t)
                throw new InvalidDataException(t);
            targets.Add(t, $"{t} size:{lines[key]}\n{t} sha512:{lines[t + " sha512"]}\n" +
                           $"{t}/files.sum sha512:{lines[t + "/files.sum sha512"]}\n");
        }
        if (targets.Count == 0 || targets.Count * 3 != lines.Count)
            throw new InvalidDataException($"Expected three facts per package in {path}");
        return targets;
    }
}
