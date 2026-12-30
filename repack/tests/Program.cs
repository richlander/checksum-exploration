using System.IO.Compression;

// ZIP-only fixtures. Stored bytes give precise control over the suffix boundary.
static (Packed Data, int Tail) Fixture(int length, int entries = 1, string comment = "")
{
    var files = new byte[length];
    using var output = new MemoryStream();
    int start;
    using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
    {
        zip.Comment = comment;
        for (int i = 0; i < entries; i++) zip.CreateEntry($"data/{i}").Open().Dispose();
        start = (int)output.Position;
        using var writer = zip.CreateEntry("files.sum", CompressionLevel.NoCompression).Open();
        writer.Write(files);
    }
    return (new Packed(output.ToArray(), files, [], false, length, 0), (int)output.Length - start);
}

await using var server = new RangeCheck();
await server.Start();
int overhead = Fixture(1).Tail - 1;
foreach (var fixture in new[] { Fixture(1), Fixture(65536 - overhead), Fixture(65537 - overhead),
                                Fixture(100, entries: 1500) })
{
    var result = await server.Test("fixture", fixture.Data);
    if (result.Tail != fixture.Tail || result.Fits != (fixture.Tail <= 65536))
        throw new Exception($"Incorrect suffix result {result} for {fixture.Tail} bytes");
    Console.WriteLine($"Tail {result.Tail} bytes, first request sufficient: {result.Fits}");
}

// A real ZIP comment moves the end record. Also reject a nonzero comment
// length when the record is at the expected offset but the comment is missing.
var malformed = Fixture(1).Data;
malformed.Archive[^2] = 1;
foreach (var invalid in new[] { Fixture(1, comment: "unexpected").Data, malformed })
{
    try
    {
        await server.Test("fixture", invalid);
        throw new Exception("Accepted an archive comment");
    }
    catch (InvalidDataException e) when (e.Message.Contains("comment"))
    {
        Console.WriteLine("Comment rule enforced");
    }
}
