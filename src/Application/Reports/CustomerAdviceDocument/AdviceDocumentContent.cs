using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>
/// What an advice document prints (advice-document §4.4): the firm block and the title, the header, the parts in their order,
/// and what the footer of every page says. Every word is here; the PDF lays it out.
/// </summary>
public sealed record AdviceDocumentContent(
    IReadOnlyList<string> FirmBlock,
    string Title,
    string Subject,
    IReadOnlyList<string> Header,
    IReadOnlyList<AdviceDocumentPart> Parts,
    string CustomerName,
    string FooterTitle);

/// <summary>One of the parts. A part with nothing to print is left out with its heading.</summary>
public sealed record AdviceDocumentPart(string Heading, IReadOnlyList<AdviceDocumentBlock> Blocks);

public abstract record AdviceDocumentBlock;

/// <summary>A heading inside a part.</summary>
public sealed record AdviceDocumentHeading(string Text) : AdviceDocumentBlock;

/// <summary>A heading under an <see cref="AdviceDocumentHeading"/>, in the size of the text.</summary>
public sealed record AdviceDocumentLabel(string Text) : AdviceDocumentBlock;

/// <summary>A sentence, or a text a person of the firm wrote with its line breaks. <paramref name="Apart"/>: it closes more than
/// the text above it, and stands a little away from it.</summary>
public sealed record AdviceDocumentText(string Text, bool Apart = false) : AdviceDocumentBlock;

public sealed record AdviceDocumentTable(
    IReadOnlyList<AdviceDocumentColumn> Columns, IReadOnlyList<IReadOnlyList<string>> Rows) : AdviceDocumentBlock;

/// <summary>A column of a table: its title, its part of the width, and whether it holds figures.</summary>
public sealed record AdviceDocumentColumn(string Title, float Width, bool Figures = false);

/// <summary>R15: what the generator read for one document.</summary>
public sealed record AdviceDocumentSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    AdviceRecordDto Record,
    bool ReplacedIsRead,
    FactFindVersionDto? FactFind,
    IReadOnlyList<AdviceDocumentFees> AdvisoryFees,
    IReadOnlyList<AdviceDocumentTradeFees> TradeFees,
    AdviceDocumentStatement? Statement,
    AdviceDocumentAdviser? Adviser,
    IReadOnlyDictionary<string, int> DecimalPlaces);

/// <summary>R25: the bands of the advisory fee schedule of a currency that applied on the given day.</summary>
public sealed record AdviceDocumentFees(string Currency, IReadOnlyList<FeeBandDto> Bands);

/// <summary>R25, R26: the bands and the limits of the trade fee schedule of a quote currency for the given day.</summary>
public sealed record AdviceDocumentTradeFees(string Currency, IReadOnlyList<FeeBandDto> Bands, decimal Minimum, decimal? Cap);

/// <summary>R27: the version of the disclosure statement as of the given day, with the sections that have a text.</summary>
public sealed record AdviceDocumentStatement(int Version, IReadOnlyList<AdviceDocumentSection> Sections);

public sealed record AdviceDocumentSection(DisclosureSection Section, string Text);

/// <summary>R27: what the firm stated about the Adviser that the record keeps as of the given day.</summary>
public sealed record AdviceDocumentAdviser(string Name, bool FinancialAdviser, string? Reliability);
