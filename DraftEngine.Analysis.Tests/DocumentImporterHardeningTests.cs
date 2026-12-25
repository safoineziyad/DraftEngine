using System.IO.Compression;
using System.Text;
using DraftEngine.Analysis;

namespace DraftEngine.Analysis.Tests;

/// <summary>Hostile import inputs are rejected before parsing, without huge allocations.</summary>
public sealed class DocumentImporterHardeningTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "de-import-" + Guid.NewGuid().ToString("N"));

    public DocumentImporterHardeningTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task TextFileAboveTheSizeLimit_IsRejected()
    {
        var path = Path.Combine(_directory, "huge.txt");
        await using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
        {
            stream.SetLength(DocumentImporter.MaxInputBytes + 1);
        }

        var error = await Assert.ThrowsAsync<DocumentImportException>(
            () => DocumentImporter.ImportAsync(path));

        Assert.Contains("limit", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DocxWithAZipBombEntry_IsRejectedBeforeOfficeOpenXmlParsesIt()
    {
        var path = Path.Combine(_directory, "bomb.docx");
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            // 8 MB of zeros compresses to a few KB: ratio far above the allowed maximum.
            var entry = archive.CreateEntry("word/document.xml", CompressionLevel.SmallestSize);
            using var stream = entry.Open();
            stream.Write(new byte[8 * 1024 * 1024]);
        }

        var error = await Assert.ThrowsAsync<DocumentImportException>(
            () => DocumentImporter.ImportAsync(path));

        Assert.Contains("compression ratio", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DocxWithTooManyEntries_IsRejected()
    {
        var path = Path.Combine(_directory, "many.docx");
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            for (var index = 0; index < DocumentImporter.MaxZipEntries + 1; index++)
            {
                archive.CreateEntry($"part-{index}.xml");
            }
        }

        var error = await Assert.ThrowsAsync<DocumentImportException>(
            () => DocumentImporter.ImportAsync(path));

        Assert.Contains("too many entries", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PdfAboveThePageLimit_IsRejected()
    {
        var path = Path.Combine(_directory, "many-pages.pdf");
        await File.WriteAllBytesAsync(path, BuildPdfWithPages(DocumentImporter.MaxPdfPages + 1));

        var error = await Assert.ThrowsAsync<DocumentImportException>(
            () => DocumentImporter.ImportAsync(path));

        Assert.Contains("too many pages", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Builds a minimal valid PDF whose page tree lists <paramref name="pageCount"/> empty pages.</summary>
    private static byte[] BuildPdfWithPages(int pageCount)
    {
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Kids [{string.Join(" ", Enumerable.Range(0, pageCount).Select(index => $"{index + 3} 0 R"))}] /Count {pageCount} >>"
        };
        for (var index = 0; index < pageCount; index++)
        {
            objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << >> >>");
        }

        var builder = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>(objects.Count);
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(builder.ToString()));
            builder.Append(index + 1).Append(" 0 obj\n").Append(objects[index]).Append("\nendobj\n");
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(builder.ToString());
        builder.Append("xref\n0 ").Append(objects.Count + 1).Append('\n');
        builder.Append("0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            builder.Append(offset.ToString("D10")).Append(" 00000 n \n");
        }
        builder.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R >>\n")
            .Append("startxref\n").Append(xrefOffset).Append("\n%%EOF\n");
        return Encoding.ASCII.GetBytes(builder.ToString());
    }
}
