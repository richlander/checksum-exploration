using System.IO.Compression;
using static ZipFormat;

const string target = "fixture 1.0.0";

// Stored ZIP entries give precise control over the suffix boundary.
static (Packed Data, int Tail) Fixture(int length, int entries = 1, string comment = "", string order = "ndf")
{
    var spec = new byte[length];
    var deps = Checksums.List([]);
    var files = Files(target, new() { ["fixture.nuspec"] = spec, ["dependencies.sum"] = deps });
    using var output = new MemoryStream();
    int start;
    using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
    {
        zip.Comment = comment;
        for (int i = 0; i < entries; i++) zip.CreateEntry($"data/{i}").Open().Dispose();
        start = (int)output.Position;
        foreach (char part in order)
        {
            var (name, bytes) = part switch
            {
                'n' => ("fixture.nuspec", spec),
                'd' => ("dependencies.sum", deps),
                'f' => ("files.sum", files),
                _ => ("extra", Array.Empty<byte>())
            };
            using var writer = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
            writer.Write(bytes);
        }
    }
    return (new Packed(output.ToArray(), files, deps, false, files.Length, deps.Length), (int)output.Length - start);
}

await using var server = new RangeCheck();
await server.Start();
int overhead = Fixture(30000).Tail - 30000; // Keep the size fact at five digits.
foreach (var fixture in new[] { Fixture(1), Fixture(65536 - overhead), Fixture(65537 - overhead),
                                Fixture(100, entries: 1500) })
{
    var result = await server.Test(target, fixture.Data);
    if (result.Tail != fixture.Tail || result.Fits != (fixture.Tail <= 65536))
        throw new Exception($"Incorrect suffix result {result} for {fixture.Tail} bytes");
    Console.WriteLine($"Tail {result.Tail} bytes, first request sufficient: {result.Fits}");
}

async Task Reject(Packed data, string message)
{
    try
    {
        await server.Test(target, data);
        throw new Exception($"Expected rejection for {message}");
    }
    catch (InvalidDataException e) when (e.Message.Contains(message))
    {
        Console.WriteLine(e.Message);
    }
}

var malformed = Fixture(1).Data;
malformed.Archive[^2] = 1;
await Reject(Fixture(1, comment: "unexpected").Data, "comment");
await Reject(malformed, "comment");
foreach (var order in new[] { "nfd", "dnf", "dfn", "fnd", "fdn", "ndfx", "nf" })
    await Reject(Fixture(1, order: order).Data, "in order");

// Present a sorted directory over a physically out-of-order archive.
var shuffled = Fixture(1, order: "dnf").Data;
var bytes = shuffled.Archive;
var cd = CentralDirectory(bytes, 0).ToArray();
byte[] reordered = [.. bytes[cd[^2]..cd[^1]], .. bytes[cd[^3]..cd[^2]]];
reordered.CopyTo(bytes, cd[^3]);
await Reject(shuffled, "local header order");

foreach (var index in new[] { 3, 2 })
{
    var corrupted = Fixture(1).Data;
    var zip = corrupted.Archive;
    int pos = CentralDirectory(zip, 0).ToArray()[^index];
    int header = I32(zip, pos + 42);
    zip[header + 30 + U16(zip, header + 26) + U16(zip, header + 28)] ^= 1;
    await Reject(corrupted, "files.sum mismatch");
}

// The resolver must stop on a full response or a suffix that starts one byte
// into the nuspec header. Even a single follow-up request fails this test.
var project = Path.GetTempFileName();
try
{
    File.WriteAllText(project, """
        <Project>
          <TargetFramework>net8.0</TargetFramework>
          <PackageReference Include="fixture" Version="1.0.0" />
        </Project>
        """);
    var archive = Fixture(65537 - overhead).Data.Archive;
    foreach (bool full in new[] { true, false })
    {
        using var client = new HttpClient(new TestResponse(archive, full)) { BaseAddress = new("http://localhost") };
        try
        {
            await SuffixGraph.Resolve(client, project);
            throw new Exception("Accepted a full or insufficient response");
        }
        catch (InvalidDataException e) when (e.Message.Contains(full ? "strict suffix" : "Incomplete suffix"))
        {
            Console.WriteLine(e.Message);
        }
    }
}
finally { File.Delete(project); }

sealed class TestResponse(byte[] archive, bool full) : HttpMessageHandler
{
    bool used;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (used || request.Method != HttpMethod.Get || request.Headers.Range?.ToString() != "bytes=-65536")
            throw new Exception($"Unexpected request {request}");
        used = true;
        if (full)
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                { Content = new ByteArrayContent(archive) });
        var content = new ByteArrayContent(archive[^65536..]);
        content.Headers.ContentRange = new(archive.Length - 65536, archive.Length - 1, archive.Length);
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.PartialContent) { Content = content });
    }
}
