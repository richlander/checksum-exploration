using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NuGet.Versioning;

record Package(string Target, byte[] Bytes, string Nuspec, string[] Dependencies, string[] Escapes)
{
    public static string Identity(string id, string version)
    {
        if (!Regex.IsMatch(id, @"^[A-Za-z0-9_][A-Za-z0-9_.-]*\z"))
            throw new InvalidDataException($"Invalid package ID {id}");
        return $"{id} {NuGetVersion.Parse(version).ToNormalizedString()}".ToLowerInvariant();
    }

    public static string FileName(string target) => target.Replace(' ', '.') + ".nupkg";

    public static Package Inspect(string target, byte[] data, Func<XElement, string>? resolve = null)
    {
        var (spec, names, dependencies) = Read(target, data);
        var deps = new SortedSet<string>(dependencies.Select(resolve ?? LowerBound), StringComparer.Ordinal);
        return new(target, data, spec, deps.ToArray(), names.Where(n => n.Contains('%')).ToArray());
    }

    // The nuspec dependency elements of every group, before any version is chosen.
    public static (string Spec, string[] Names, XElement[] Dependencies) Read(string target, byte[] data)
    {
        using var zip = new ZipArchive(new MemoryStream(data));
        var names = zip.Entries.Select(e => e.FullName).ToArray();
        var spec = zip.Entries.Single(e => !e.FullName.Contains('/') &&
                                           e.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        using var stream = spec.Open();
        var root = XElement.Load(stream);
        XNamespace ns = root.Name.Namespace;
        var meta = root.Element(ns + "metadata")!;
        if (Identity(meta.Element(ns + "id")!.Value, meta.Element(ns + "version")!.Value) != target)
            throw new InvalidDataException($"Mismatched nuspec for {target}");
        return (spec.FullName, names, (meta.Element(ns + "dependencies")?.Descendants(ns + "dependency") ?? []).ToArray());
    }

    public static string LowerBound(XElement dep)
    {
        var range = (string?)dep.Attribute("version");
        if (range is null || !VersionRange.TryParse(range, out var parsed) || !parsed.IsMinInclusive ||
            parsed.MinVersion is null || parsed.IsFloating)
            throw new InvalidDataException($"Expected an inclusive lower bound for {dep}");
        return Identity(dep.Attribute("id")!.Value, parsed.MinVersion.ToNormalizedString());
    }
}
