using System.IO.Compression;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using static ZipFormat;

record Slice(string Path, int Start, int Bytes);
record RangeResult(int Tail, bool Fits, Slice? Library);

sealed class RangeCheck : IAsyncDisposable
{
    public const int SuffixBytes = 64 * 1024;
    readonly WebApplication app;
    readonly HttpClient client = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
    byte[] archive = [];

    public RangeCheck()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Logging.ClearProviders();
        builder.Services.AddRouting();
        builder.WebHost.UseKestrel(o => o.Listen(IPAddress.Loopback, 0));
        app = builder.Build();
        app.MapGet("/test.nupkg", () => Results.Bytes(archive, enableRangeProcessing: true));
    }

    public async Task Start()
    {
        await app.StartAsync();
        client.BaseAddress = new Uri(app.Urls.Single());
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.DisposeAsync();
    }

    async Task<byte[]> Fetch(int start, int count, bool suffix = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test.nupkg");
        request.Headers.Range = suffix ? new RangeHeaderValue(null, SuffixBytes) : new(start, start + count - 1);
        using var response = await client.SendAsync(request);
        var range = response.Content.Headers.ContentRange;
        byte[] bytes = await response.Content.ReadAsByteArrayAsync();
        if (response.StatusCode != HttpStatusCode.PartialContent || range?.From != start ||
            range.To != start + count - 1 || range.Length != archive.Length || bytes.Length != count)
            throw new InvalidDataException($"Unexpected range response {response.StatusCode} {range}");
        return bytes;
    }

    static string Name(byte[] tail, int pos) => Encoding.UTF8.GetString(tail, pos + 46, U16(tail, pos + 28));

    static byte[] Extract(byte[] response, byte[] tail, int directoryEntry)
    {
        string name = Name(tail, directoryEntry);
        int method = U16(tail, directoryEntry + 10);
        int compressed = I32(tail, directoryEntry + 20);
        int size = I32(tail, directoryEntry + 24);
        int header = 30 + U16(response, 26) + U16(response, 28);
        if (I32(response, 0) != 0x04034b50 || U16(response, 8) != method ||
            I32(response, 18) != compressed || I32(response, 22) != size ||
            compressed != response.Length - header || Encoding.UTF8.GetString(response, 30, U16(response, 26)) != name)
            throw new InvalidDataException($"Bad local header for {name}");
        if (method == 0 && compressed == size) return response[header..];
        if (method != 8) throw new InvalidDataException($"Invalid compression for {name}");
        using var payload = new MemoryStream(response, header, compressed, writable: false);
        using var deflate = new DeflateStream(payload, CompressionMode.Decompress);
        var data = new byte[size];
        deflate.ReadExactly(data);
        if (deflate.ReadByte() != -1) throw new InvalidDataException($"Unexpected length for {name}");
        return data;
    }

    public async Task<RangeResult> Test(string target, Packed p)
    {
        archive = p.Archive;
        int size = archive.Length;
        int firstStart = Math.Max(0, size - SuffixBytes);
        int start = firstStart;
        byte[] suffix = await Fetch(start, size - start, suffix: true);

        // Reuse any bytes that arrived in the first response. If a range straddles
        // its start, fetch only the missing prefix of that range.
        async Task<byte[]> Entry(int offset, int end)
        {
            if (offset < 0 || end <= offset || end > size)
                throw new InvalidDataException($"Invalid ZIP entry range for {target}");
            if (offset >= start) return suffix[(offset - start)..(end - start)];
            var prefix = await Fetch(offset, Math.Min(end, start) - offset);
            if (end <= start) return prefix;
            return [.. prefix, .. suffix.AsSpan(0, end - start)];
        }

        int directory = DirectoryOffset(suffix);
        if (directory < start)
        {
            suffix = await Entry(directory, size);
            start = directory;
        }
        int[] cd = CentralDirectory(suffix, start).ToArray();
        if (cd.Length == 0 || Name(suffix, cd[^1]) != "files.sum")
            throw new InvalidDataException($"Expected files.sum last for {target}");
        int listStart = I32(suffix, cd[^1] + 42);
        bool fits = listStart >= firstStart;
        var files = Extract(await Entry(listStart, directory), suffix, cd[^1]);
        if (Checksums.Sha(files) != Checksums.Sha(p.Files) || Checksums.Sha3(files) != Checksums.Sha3(p.Files))
            throw new InvalidDataException("Wrong files.sum digest");

        int index = Array.FindIndex(cd, pos => Name(suffix, pos).StartsWith("lib/", StringComparison.Ordinal) &&
                                               Name(suffix, pos).EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        Slice? slice = null;
        if (index >= 0)
        {
            string name = Name(suffix, cd[index]);
            int offset = I32(suffix, cd[index] + 42);
            int end = I32(suffix, cd[index + 1] + 42);
            var library = Extract(await Entry(offset, end), suffix, cd[index]);
            if (!Encoding.UTF8.GetString(files).Contains(Checksums.Facts(target + "/" + name, library), StringComparison.Ordinal))
                throw new InvalidDataException($"Library mismatch for {target}/{name}");
            slice = new(name, offset, end - offset);
        }
        return new(size - listStart, fits, slice);
    }
}
