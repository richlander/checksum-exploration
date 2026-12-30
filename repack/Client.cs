using System.Diagnostics;
using System.Text.Json;

static class Client
{
    static async Task<(int Code, string Output)> Run(string cwd, string cache, string exe, params string[] args)
    {
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        info.Environment["NUGET_PACKAGES"] = cache;
        info.Environment["NUGET_HTTP_CACHE_PATH"] = cache + "-http";
        info.Environment["NUGET_PLUGINS_CACHE_PATH"] = cache + "-plugins";
        using var process = Process.Start(info)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await stdout + await stderr);
    }

    static Task<(int Code, string Output)> Restore(string temp, string cache, string source) =>
        Run(temp, cache, "dotnet", "restore", "Example.csproj", "--source", source, "--force",
            "--packages", cache, "--no-http-cache", "-p:NuGetAudit=false", "-p:RestoreFallbackFolders=");

    public static async Task Prepare(string temp)
    {
        File.Copy("csharp-example/Example.csproj", Path.Combine(temp, "Example.csproj"));
        File.Copy("csharp-example/Program.cs", Path.Combine(temp, "Program.cs"));
        // Obtain any SDK targeting packs in isolation. Only those packs enter the local feed.
        string cache = Path.Combine(temp, "prerequisites");
        var result = await Restore(temp, cache, "https://api.nuget.org/v3/index.json");
        if (result.Code != 0) throw new InvalidOperationException(result.Output);
    }

    public static async Task<string> Check(string temp, string feed, string sums, string[] targets, SuffixGraph graph)
    {
        var sandbox = Directory.CreateTempSubdirectory(Path.GetFileName(feed) + "-");
        try
        {
            var verify = await Run(sandbox.FullName, Path.Combine(temp, "unused"), "bash",
                Path.GetFullPath("csharp-example/verify.sh"), "--repacked", feed, sums);
            if (verify.Code != 0) throw new InvalidDataException(verify.Output);
            Console.WriteLine(verify.Output.Trim());
        }
        finally { sandbox.Delete(true); }

        var packs = new List<string>();
        string prerequisites = Path.Combine(temp, "prerequisites");
        foreach (var dir in Directory.GetDirectories(prerequisites))
        {
            string id = Path.GetFileName(dir);
            if (id is "microsoft.netcore.app.ref" or "microsoft.aspnetcore.app.ref" ||
                id.StartsWith("microsoft.netcore.app.host.", StringComparison.Ordinal))
                foreach (var file in Directory.GetFiles(dir, "*.nupkg", SearchOption.AllDirectories))
                {
                    string pack = Path.Combine(feed, Path.GetFileName(file));
                    File.Copy(file, pack);
                    packs.Add(pack);
                }
        }
        string cache = Path.Combine(temp, Path.GetFileName(feed));
        if (Directory.Exists(Path.Combine(temp, "obj"))) Directory.Delete(Path.Combine(temp, "obj"), true);
        var result = await Restore(temp, cache, feed);
        foreach (var pack in packs) File.Delete(pack);
        if (result.Code != 0)
        {
            Console.Error.WriteLine(result.Output);
            return "Verifier passed. Restore failed. " + result.Output.Trim().Replace("\n", " ").Replace(temp, "<scratch>");
        }
        var assets = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(temp, "obj", "project.assets.json")));
        graph.Compare(assets.RootElement);
        var restored = assets.RootElement.GetProperty("libraries").EnumerateObject()
            .Where(p => p.Value.GetProperty("type").GetString() == "package")
            .Select(p => p.Name.ToLowerInvariant().Replace('/', ' ')).Order(StringComparer.Ordinal);
        if (!restored.SequenceEqual(targets)) throw new InvalidDataException("Wrong restore graph");
        int files = 0, deps = 0, lower = 0;
        foreach (string target in targets)
        {
            var path = target.Replace(' ', '/');
            var folder = Path.Combine(cache, path);
            var archive = Package.FileName(target);
            if (!File.ReadAllBytes(Path.Combine(folder, archive)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(feed, archive))))
                throw new InvalidDataException($"Unexpected cached bytes for {target}");
            foreach (string name in new[] { "files.sum", "dependencies.sum" })
            {
                if (!File.Exists(Path.Combine(folder, name))) continue;
                if (!File.ReadAllBytes(Path.Combine(folder, name)).AsSpan().SequenceEqual(
                    File.ReadAllBytes(Path.Combine(sums, "packages", path, name))))
                    throw new InvalidDataException($"Changed {name} for {target}");
                if (name == "files.sum") files++;
                else deps++;
            }
            if (Directory.EnumerateFiles(folder, "*.nuspec").Select(Path.GetFileName).Contains(target.Split(' ')[0] + ".nuspec"))
                lower++;
        }
        return $"Verifier passed. Restored {targets.Length} exact archives. Identical root files in cache: files.sum {files}, dependencies.sum {deps}. Lowercase nuspecs {lower}.";
    }
}
