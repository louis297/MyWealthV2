namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>A piece of a section of a Fund Update. One that is <see cref="WithNext"/> stays on the page of the piece after it.</summary>
public abstract record FundUpdateBlock
{
    public bool WithNext { get; init; }
}

public sealed record FundUpdateText(string Text) : FundUpdateBlock;

/// <summary>A heading inside a section. It stays on the page of the block after it.</summary>
public sealed record FundUpdateSubheading(string Text) : FundUpdateBlock;

/// <summary>A table: the titles of its columns, or none, its rows, the relative widths, and how many of its last columns are of figures,
/// which stand at the right. A table with figures is short, and is kept whole on a page.</summary>
public sealed record FundUpdateTable(
    IReadOnlyList<string>? Columns, IReadOnlyList<IReadOnlyList<string>> Rows, IReadOnlyList<float> Widths, int FigureColumns = 1) : FundUpdateBlock;

/// <summary>A drawing as an SVG document, with its size in points.</summary>
public sealed record FundUpdateDrawing(string Svg, double Width, double Height) : FundUpdateBlock;

public sealed record FundUpdateSection(string Title, IReadOnlyList<FundUpdateBlock> Blocks);

/// <summary>Everything a Fund Update prints, in its order.</summary>
public sealed record FundUpdateContent(
    IReadOnlyList<string> FirmBlock, IReadOnlyList<string> Header, IReadOnlyList<FundUpdateSection> Sections, string FooterTitle);

/// <summary>The words of a Fund Update (docs/features/fund-update.md R34 to R38).</summary>
public static class FundUpdateReport
{
    public static FundUpdateContent Build(FundUpdateSources sources, DateTimeOffset madeAt) =>
        new([], [], [.. Enumerable.Range(0, 10).Select(_ => new FundUpdateSection("", []))], "");
}
