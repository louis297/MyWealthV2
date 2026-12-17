using System.IO.Compression;

namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>Due-diligence-file-and-register R16: the archive of a file: the PDF and, under <c>copies/</c>, each copy that
/// was read, by the name <see cref="FileCopy.ArchiveName"/> gives it.</summary>
public static class DueDiligenceFileArchive
{
    public const string PdfName = "due-diligence-file.pdf";

    public static byte[] Pack(byte[] pdf, IReadOnlyList<(string Name, byte[] Bytes)> copies, string pdfName = PdfName)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentNullException.ThrowIfNull(copies);
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(archive, pdfName, pdf);
            foreach (var (name, bytes) in copies)
            {
                Add(archive, name, bytes);
            }
        }

        return stream.ToArray();
    }

    private static void Add(ZipArchive archive, string name, byte[] bytes)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        using var target = entry.Open();
        target.Write(bytes);
    }
}
