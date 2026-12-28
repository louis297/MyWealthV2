using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// What a trade confirmation or a trade cancellation notice prints (trade-confirmation §4.5): the firm block and the
/// title, the header, the blocks in their order, and what the footer of every page says. Every word is here; the PDF
/// lays it out.
/// </summary>
public sealed record TradeConfirmationContent(
    IReadOnlyList<string> FirmBlock,
    string Title,
    IReadOnlyList<string> Header,
    IReadOnlyList<TradeConfirmationBlock> Blocks,
    string CustomerName,
    string FooterTitle,
    string? CheckFailure);

/// <summary>A block of the page: a heading, a sentence, a table of labels and values, or a table of rows.</summary>
public abstract record TradeConfirmationBlock;

public sealed record TradeConfirmationHeading(string Text) : TradeConfirmationBlock;

/// <summary>Fund-tax-statements R20: a heading of a part of a section.</summary>
public sealed record TradeConfirmationSubheading(string Text) : TradeConfirmationBlock;

public sealed record TradeConfirmationText(string Text) : TradeConfirmationBlock;

public sealed record TradeConfirmationLines(IReadOnlyList<TradeConfirmationLine> Lines) : TradeConfirmationBlock;

public sealed record TradeConfirmationLine(string Label, string Value);

/// <summary>Fund-pricing-errors R38: a table with its column titles, a cell per column in each row, and the relative widths of the
/// columns.</summary>
public sealed record TradeConfirmationTable(
    IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, IReadOnlyList<float> Widths) : TradeConfirmationBlock;

/// <summary>
/// R15: what the generator read for one document. The Transaction of the fill with its legs on the Account, the
/// Reversal when there is one, the order, the Instrument, and the names.
/// </summary>
public sealed record TradeConfirmationSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    string AccountName,
    string AccountCurrency,
    TradeOrderSource Order,
    TradeFillSource Fill,
    TradeTransactionSource Transaction,
    TradeReversalSource? Reversal,
    IReadOnlyDictionary<string, int> DecimalPlaces);

/// <summary>The order of the fill: its side, quantity and placed time, and whether a rebalance made it.</summary>
public sealed record TradeOrderSource(OrderSide Side, decimal Quantity, DateTimeOffset PlacedAt, bool OfRebalance);

/// <summary>The fill: its status, the net cash stored when it was posted (orders R31), and its break.</summary>
public sealed record TradeFillSource(
    OrderFillStatus Status,
    decimal? NetCash,
    DateTimeOffset? BrokenAt,
    string? BreakReason,
    FillBreakOutcome? BreakOutcome);

/// <summary>
/// The Transaction of the fill: its reference, its booking, the security leg, the <c>Principal</c> and <c>Fee</c> cash
/// legs on the Account (signed), its execution detail and its FX detail.
/// </summary>
public sealed record TradeTransactionSource(
    Guid PublicId,
    DateTimeOffset BookedAt,
    string Symbol,
    string InstrumentName,
    string QuoteCurrency,
    decimal Quantity,
    decimal Principal,
    decimal? Fee,
    decimal Price,
    DateOnly TradeDate,
    DateOnly SettlementDate,
    string? BrokerReference,
    TradeFxSource? Fx);

public sealed record TradeFxSource(string BaseCurrency, string QuoteCurrency, decimal Rate, DateOnly RateAsOfDate);

/// <summary>The Reversal of the fill's Transaction: its reference, its booking, and its net cash on the Account.</summary>
public sealed record TradeReversalSource(Guid PublicId, DateTimeOffset BookedAt, decimal NetCash);
