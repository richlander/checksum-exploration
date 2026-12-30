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

sealed class RangeCheck : IAsyncDisposable
{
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

    async Task<byte[]> Fetch(int start, int count, bool suffix)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test.nupkg");
        request.Headers.Range = suffix ? new RangeHeaderValue(null, count) : new(start, start + count - 1);
        using var response = await client.SendAsync(request);
        var range = response.Content.Headers.ContentRange;
        byte[] bytes = await response.Content.ReadAsByteArrayAsync();
        if (response.StatusCode != HttpStatusCode.PartialContent || range?.From != start ||
            range.To != start + count - 1 || range.Length != archive.Length || bytes.Length != count)
            throw new InvalidDataException($"Unexpected range response {response.StatusCode} {range}");
        return bytes;
    }

    static string Name(byte[] tail, int pos) => Encoding.UTF8.GetString(tail, pos + 46, U16(tail, pos + 28));

    public async Task<Slice?> Test(string target, Packed p)
    {
        archive = p.Archive;
        int start = archive.Length - p.Tail;
        byte[] tail = await Fetch(start, p.Tail, true);
        int[] cd = CentralDirectory(tail, start).ToArray();
        int content = 30 + U16(tail, 26) + U16(tail, 28);
        if (I32(tail, 0) != 0x04034b50 || Name(tail, cd[^1]) != "files.sum" ||
            Encoding.UTF8.GetString(tail, 30, U16(tail, 26)) != "files.sum" ||
            I32(tail, cd[^1] + 42) != start || content + I32(tail, 18) != cd[0])
            throw new InvalidDataException($"Bad files.sum tail for {target}");
        var files = tail[content..cd[0]];
        if (Checksums.Sha(files) != Checksums.Sha(p.Files) || Checksums.Sha3(files) != Checksums.Sha3(p.Files))
            throw new InvalidDataException("Wrong files.sum digest");

        // Choose a library using only the central directory received over HTTP.
        int index = Array.FindIndex(cd, pos => Name(tail, pos).StartsWith("lib/", StringComparison.Ordinal) &&
                                               Name(tail, pos).EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        if (index < 0) return null;
        string name = Name(tail, cd[index]);
        int offset = I32(tail, cd[index] + 42);
        int length = I32(tail, cd[index + 1] + 42) - offset;
        if (length + tail.Length >= archive.Length) throw new InvalidDataException("Expected a partial download");
        byte[] local = await Fetch(offset, length, false);
        int header = 30 + U16(local, 26) + U16(local, 28);
        if (I32(local, 0) != 0x04034b50 || U16(local, 8) != 0 || I32(local, 18) != local.Length - header ||
            Encoding.UTF8.GetString(local, 30, U16(local, 26)) != name ||
            !Encoding.UTF8.GetString(files).Contains(Checksums.Facts(target + "/" + name, local[header..]), StringComparison.Ordinal))
            throw new InvalidDataException($"Library mismatch for {target}/{name}");
        return new(name, offset, length);
    }
}
