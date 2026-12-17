using MyWealthV2.Application.DueDiligence.File;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>
/// Due-diligence-reliance R25: the words of a reliance file, from its content alone. The one place they are chosen; the
/// renderer of a due diligence file lays them out. No I/O.
/// </summary>
public static class RelianceFile
{
    public const string Title = "Reliance file";

    /// <summary>R25: the content of the PDF of a reliance file made for <paramref name="firmName"/> at
    /// <paramref name="madeAt"/>; <paramref name="copies"/> is null for a file without copies.</summary>
    public static DueDiligenceFileContent Build(
        RelianceFileContent content, string firmName, DateTimeOffset madeAt, FileArchiveCopies? copies) =>
        throw new NotImplementedException();
}
