namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>Due-diligence-file-and-register §4.5: what a line of a section of the file is.</summary>
public enum FileLineKind
{
    /// <summary>A heading inside a section: a submission, a party, a document.</summary>
    Heading,

    /// <summary>A label and its value.</summary>
    Field,

    /// <summary>A sentence on its own.</summary>
    Sentence
}

/// <summary>A line of a section of the file. <see cref="Indent"/> is the depth under the headings before it.</summary>
public sealed record FileLine(FileLineKind Kind, string Text, string? Value = null, int Indent = 0)
{
    public static FileLine Heading(string text, int indent = 0) => new(FileLineKind.Heading, text, null, indent);

    public static FileLine Field(string label, string value, int indent = 0) => new(FileLineKind.Field, label, value, indent);

    public static FileLine Sentence(string text, int indent = 0) => new(FileLineKind.Sentence, text, null, indent);
}

/// <summary>A numbered section of the file, with its title and its lines.</summary>
public sealed record FileSection(int Number, string Title, IReadOnlyList<FileLine> Lines);

/// <summary>
/// Due-diligence-file-and-register R22 to R31: the content of the PDF of a due diligence file as plain records. The words
/// are chosen in <see cref="DueDiligenceFile.Build"/> and nowhere else; the renderer lays them out.
/// </summary>
public sealed record DueDiligenceFileContent(
    string Title,
    IReadOnlyList<string> Header,
    IReadOnlyList<FileSection> Sections,
    string FirmName,
    string FooterText);

/// <summary>R16: a copy of a document of the file, numbered in the order of section 3.</summary>
public sealed record FileCopy(int Number, string DocumentType, IdentityDocumentCopyDto Copy)
{
    /// <summary>R16: the name of the copy in the archive, with no name of a person and no document number.</summary>
    public string ArchiveName =>
        $"copies/{Number:00}-{DocumentType}-{Copy.Id:D}{Domain.Entities.IdentityDocumentFile.ExtensionOf(Copy.ContentType)}";
}

/// <summary>R16, R22: what an archive holds: the copies put in, by id, and the number left out.</summary>
public sealed record FileArchiveCopies(IReadOnlySet<Guid> Included, int Missing);
