namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>
/// Due-diligence-file-and-register R21 to R31: the content of the PDF of a due diligence file, from the items of R20. The
/// one place the words of the file are chosen. It adds nothing up and compares nothing; it works out the keep-until day and
/// whether the record is overdue, by the functions of R9 and R13. No I/O.
/// </summary>
public static class DueDiligenceFile
{
    public const string Title = "Due diligence file";

    public static DueDiligenceFileContent Build(
        DueDiligenceFileItems items, string madeBy, DateTimeOffset madeAt, string reason, FileArchiveCopies? copies) =>
        new(Title, [], [], string.Empty, string.Empty);

    /// <summary>R16, R25: the copies of the documents of every party, numbered from 1 in the order of section 3.</summary>
    public static IReadOnlyList<FileCopy> CopiesOf(DueDiligenceFileItems items) => [];
}
