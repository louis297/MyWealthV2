using System.Globalization;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>The status of a Customer Statement (docs/features/customer-statement.md R14).</summary>
public enum StatementStatus
{
    Complete,
    Incomplete
}

/// <summary>
/// The content of a Customer Statement (customer-statement §4.4): its header, its seven numbered sections and what the
/// footer of every page says, with the failure of a check of R11 when one failed. Plain records:
/// <see cref="CustomerStatementReport.Build"/> chooses every word and figure, and <see cref="CustomerStatementPdf.Render"/>
/// only lays them out.
/// </summary>
public sealed record CustomerStatementContent(
    IReadOnlyList<string> FirmBlock,
    string Title,
    IReadOnlyList<string> Header,
    IReadOnlyList<StatementSection> Sections,
    StatementStatus Status,
    string CustomerName,
    DateOnly From,
    DateOnly To,
    string? CheckFailure)
{
    /// <summary>§4.4: the title in the footer of every page.</summary>
    public string FooterTitle =>
        string.Create(CultureInfo.InvariantCulture, $"Customer Statement, {From:yyyy-MM-dd} to {To:yyyy-MM-dd}");

    /// <summary>R14: "Incomplete" in the footer of every page; nothing for a complete statement.</summary>
    public string? FooterStatus => Status == StatementStatus.Incomplete ? "Incomplete" : null;
}

/// <summary>One numbered section: its title, such as "1. Summary", and its blocks in order.</summary>
public sealed record StatementSection(string Title, IReadOnlyList<StatementBlock> Blocks);

/// <summary>A block of a section: a line of text or a table.</summary>
public abstract record StatementBlock;

/// <summary>A line of text. A heading starts a part of a section, such as the block of one account.</summary>
public sealed record StatementText(string Text, bool Heading = false) : StatementBlock;

/// <summary>A table: its column titles and its rows, each row a cell per column.</summary>
public sealed record StatementTable(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows) : StatementBlock;

/// <summary>
/// What the statement prints besides the performance read (customer-statement R10 (b) to (e)), each as it is stored or
/// read. <see cref="Transactions"/> are the Transactions of the period with a leg on an account of the statement, in the
/// order of their <c>bookedAt</c>, then of the Transaction; <see cref="Originals"/> the Transactions a Reversal of the
/// period names, by id.
/// </summary>
public sealed record CustomerStatementSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    IReadOnlyList<StatementAccount> Accounts,
    IReadOnlyList<string> ExternalAccounts,
    IReadOnlyList<TransactionDto> Transactions,
    IReadOnlyDictionary<Guid, TransactionDto> Originals,
    IReadOnlyDictionary<string, string> Custodians,
    IReadOnlyDictionary<string, int> DecimalPlaces);

/// <summary>
/// An account of the statement (R10 (b), R12): its closing day and, when it has one, its opening day, with the stored
/// valuation of each day or none when an expected valuation is missing. <see cref="FirstDay"/> is the first day of the
/// account; <see cref="ClosedOn"/> the day its closure completed, when it did before the end of the period.
/// </summary>
public sealed record StatementAccount(
    Guid Id,
    string Name,
    string Currency,
    DateOnly FirstDay,
    DateOnly? OpeningDay,
    StatementValuation? Opening,
    DateOnly ClosingDay,
    StatementValuation? Closing,
    DateOnly? ClosedOn);

/// <summary>A stored valuation of one account and day (valuation-run R18, cost-on-a-past-day R24).</summary>
public sealed record StatementValuation(
    DateOnly Date,
    decimal Cash,
    decimal HoldingsValue,
    decimal Total,
    IReadOnlyList<StatementHolding> Lines);

/// <summary>One stored line, with the symbol and the name of its Instrument.</summary>
public sealed record StatementHolding(
    Guid InstrumentId,
    string Symbol,
    string Name,
    decimal Quantity,
    decimal LedgerQuantity,
    ValuationLineStatus Status,
    decimal? PriceAmount,
    string? PriceCurrency,
    DateOnly? PriceDate,
    decimal? MarketValue,
    decimal? Value,
    ValuationCostStatus CostStatus,
    decimal? Cost,
    string? CostCurrency,
    decimal? UnrealisedGain);
