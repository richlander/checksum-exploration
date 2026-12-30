using System.Runtime.InteropServices;
using System.Security.Cryptography;

if (args.Length != 2)
    throw new ArgumentException("Expected the input archive directory and an environment label");

var variant = Path.Combine("repacked", "keep-rename-decode", "packages");
var project = Checksums.ReadProject("csharp-example/packages.sum");
foreach (var (target, expected) in project.OrderBy(pair => pair.Key, StringComparer.Ordinal))
{
    byte[] original = File.ReadAllBytes(Path.Combine(args[0], Package.FileName(target)));
    var originalList = ZipFormat.Files(target, ZipFormat.Read(original));
    if (Checksums.PackageFacts(target, original, originalList, false) != expected)
        throw new InvalidDataException($"Wrong published input for {target}");

    // Keep the dependency observations constant, including those for other
    // packages under test. Repacking children first would change the experiment.
    var folder = Path.Combine(variant, target.Replace(' ', '/'));
    var observations = File.ReadLines(Path.Combine(folder, "dependencies.sum")).Skip(1)
        .GroupBy(line => line[..line.LastIndexOf(' ')].Split('/')[0])
        .ToDictionary(group => group.Key, group => string.Concat(group.Select(line => line + "\n")));
    var packed = ZipFormat.Pack(Package.Inspect(target, original), new(true, true, true), observations);
    if (!packed.Dependencies.SequenceEqual(File.ReadAllBytes(Path.Combine(folder, "dependencies.sum"))) ||
        !packed.Files.SequenceEqual(File.ReadAllBytes(Path.Combine(folder, "files.sum"))))
        throw new InvalidDataException($"Checksum inputs or content differ for {target}");

    // Separate compressed payload changes from changes to ZIP bookkeeping.
    using var payloads = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
    var bytes = packed.Archive;
    var directory = ZipFormat.CentralDirectory(bytes, 0).ToArray();
    foreach (int pos in directory)
    {
        int local = ZipFormat.I32(bytes, pos + 42);
        int start = local + 30 + ZipFormat.U16(bytes, local + 26) + ZipFormat.U16(bytes, local + 28);
        payloads.AppendData(bytes, pos + 20, 4); // little-endian compressed length
        payloads.AppendData(bytes, start, ZipFormat.I32(bytes, pos + 20));
    }
    Console.WriteLine(string.Join('\t', args[1], RuntimeInformation.ProcessArchitecture,
        RuntimeInformation.FrameworkDescription.Replace(".NET ", ""), target, bytes.Length,
        Checksums.Sha(bytes), Checksums.Sha(packed.Files),
        Convert.ToHexString(payloads.GetHashAndReset()).ToLowerInvariant()));
}
