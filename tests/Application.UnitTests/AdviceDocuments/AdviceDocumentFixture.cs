using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.UnitTests.AdviceDocuments;

/// <summary>The record of advice-document §1.1, the advice Alex Adviser gave Riley Chen, and what it rests on.</summary>
internal static class AdviceDocumentFixture
{
    public const string Firm = "Demo Wealth Limited";
    public const string Conflicts = "FIRM-ONLY-CONFLICTS";
    public const string ExtraCare = "FIRM-ONLY-EXTRA-CARE";
    public const string DecisionNote = "FIRM-ONLY-DECISION";
    public const string StatedBy = "FIRM-ONLY-STATED-BY";

    public static readonly DateOnly GivenOn = new(2026, 12, 29);
    public static readonly DateTimeOffset GeneratedAt = new(2026, 12, 29, 3, 20, 10, TimeSpan.Zero);

    private static readonly DateOnly ToldOn = new(2026, 12, 23);
    private static readonly DateTimeOffset GivenAt = new(2026, 12, 29, 3, 20, 0, TimeSpan.Zero);

    public static AdvicePortfolioDto Growth { get; } = new(
        Guid.NewGuid(),
        "Growth 80/20",
        "NZD",
        "Four fifths in shares and one fifth in bonds.",
        "Growth over ten years or more.",
        [new SuitedProfileDto("Growth", true)],
        GivenAt,
        new PurposeStatedByDto(Guid.NewGuid(), StatedBy),
        [Line("BND", "Kiwi Bond Fund", 20m, 2), Line("SHR", "World Share Fund", 80m, 1)],
        new AssetMixDto(
            [new AssetShareDto("InternationalEquities", 80m), new AssetShareDto("NewZealandFixedInterest", 20m)], 0m, 80m));

    /// <summary>A recommendation for a new account, with every text of §1.1.</summary>
    public static AdviceRecommendationDto Assign { get; } = new(
        Guid.NewGuid(), null, "Assign", Growth, null, [new AdviceGoalDto(Guid.NewGuid(), "Retire at 65")],
        "You will not need this money for 25 years.", "More growth than the bank pays.",
        "The value can fall by a third or more in a bad year.", "A term deposit and a balanced portfolio.", null, null, "Named", []);

    public static AdviceRecordDto Record { get; } = new(
        Guid.Parse("0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03"),
        "Given",
        "Investing your savings for retirement",
        new AdviceScopeDto("An investment plan for the savings you hold at the bank.", "We give no advice on the mortgage.", ToldOn),
        null,
        null,
        null,
        new AdviceFactFindDto(1, []),
        new AdviceRiskProfileDto(Guid.NewGuid(), ToldOn, "Growth", "You accept large falls for more growth.", Withdrawn: true),
        new FactFindNetWorthDto(
            GivenAt, [NetWorthOf("AUD", 1200m), NetWorthOf("NZD", 34000.5m)], new FoldedTotalDto("NZD", 35304.27m, true, []), []),
        [Assign],
        [],
        "Keep three months of spending at the bank.",
        new AdviceConductDto(Conflicts, ExtraCare),
        new AdviceRecordDisclosureDto("Incomplete"),
        [],
        new AdviceGivenDto(
            GivenOn, "Email", GivenAt, new PersonRefDto(Guid.NewGuid(), "Tess Admin"), new PersonRefDto(Guid.NewGuid(), "Alex Adviser")),
        Decision,
        [Decision],
        null,
        null,
        null,
        GivenAt,
        "AAAAAAAAAAE=");

    public static AdviceDocumentSources Sources { get; } = new(
        "Demo Wealth",
        FirmDetails.Create(Firm, "1 Queen Street\nAuckland 1010", "help@firm.example", "Example only."),
        "Riley Chen",
        Record,
        ReplacedIsRead: false,
        new FactFindVersionDto(
            1,
            new FactFindSituationDto(
                ToldOn,
                [
                    new FactFindLineDto("Income", "Salary", 92000m, "NZD"), new FactFindLineDto("Spending", "Living", 61000m, "NZD"),
                    new FactFindLineDto("Asset", "Savings at the bank", 180000m, "NZD"), new FactFindLineDto("Debt", "Mortgage", 240000m, "NZD")
                ],
                new FactFindAmountDto(18000m, "NZD"),
                "The house is shared with a partner."),
            new FactFindTextDto(ToldOn, "A plan for the money at the bank."),
            new FactFindTextDto(ToldOn, "Has held a share fund before."),
            new FactFindGoalsDto(
                ToldOn,
                [
                    new FactFindGoalDto(
                        Guid.NewGuid(), "Retire at 65", new FactFindAmountDto(900000m, "NZD"), new DateOnly(2051, 6, 30), "Essential"),
                    new FactFindGoalDto(Guid.NewGuid(), "Travel", null, null, "NiceToHave")
                ]),
            [],
            [new FactFindTotalDto("NZD", 92000m, 61000m, 180000m, 240000m)],
            null,
            GivenAt,
            true,
            []),
        [new AdviceDocumentFees("NZD", [new FeeBandDto(0m, 1.1m), new FeeBandDto(500000m, 0.75m)])],
        [
            new AdviceDocumentTradeFees("NZD", [new FeeBandDto(0m, 0.35m)], 15m, 400m),
            new AdviceDocumentTradeFees("USD", [new FeeBandDto(0m, 0.5m)], 0m, null)
        ],
        new AdviceDocumentStatement(
            1,
            [
                new AdviceDocumentSection(DisclosureSection.Complaints, "Write to complaints@firm.example."),
                new AdviceDocumentSection(DisclosureSection.Products, "We give advice on our own model portfolios.")
            ]),
        new AdviceDocumentAdviser("Alex Adviser", FinancialAdviser: true, "Censured on 1 March 2026."),
        new Dictionary<string, int> { ["NZD"] = 2, ["AUD"] = 2, ["USD"] = 2, ["JPY"] = 0 });

    public static AdviceDocumentContent Build(AdviceDocumentSources? sources = null) =>
        AdviceDocumentReport.Build(sources ?? Sources, GeneratedAt);

    /// <summary>The example with another record.</summary>
    public static AdviceDocumentContent BuildWith(Func<AdviceRecordDto, AdviceRecordDto> change) =>
        Build(Sources with { Record = change(Record) });

    /// <summary>The blocks of a part, one line each: a heading after "# ", a label after "- ", a row of a table with its cells
    /// between bars, the titles of its columns first.</summary>
    public static List<string> Lines(AdviceDocumentContent content, string heading) =>
        content.Parts.Where(part => part.Heading == heading).SelectMany(part => part.Blocks).SelectMany(LinesOf).ToList();

    public static List<string> AllText(AdviceDocumentContent content) =>
    [
        .. content.FirmBlock, content.Title, content.Subject, .. content.Header,
        .. content.Parts.SelectMany(part => part.Blocks.SelectMany(LinesOf).Prepend(part.Heading)), content.CustomerName, content.FooterTitle
    ];

    private static IEnumerable<string> LinesOf(AdviceDocumentBlock block) => block switch
    {
        AdviceDocumentHeading heading => [$"# {heading.Text}"],
        AdviceDocumentLabel label => [$"- {label.Text}"],
        AdviceDocumentText text => [text.Text],
        AdviceDocumentTable table =>
            [string.Join(" | ", table.Columns.Select(column => column.Title)), .. table.Rows.Select(row => string.Join(" | ", row))],
        _ => throw new ArgumentOutOfRangeException(nameof(block))
    };

    private static AdviceDecisionDto Decision =>
        new("Accepted", GivenOn, "Phone", DecisionNote, DecisionNote, new PersonRefDto(Guid.NewGuid(), DecisionNote), GivenAt);

    private static PortfolioLineDto Line(string symbol, string name, decimal weight, int order) => new()
    {
        InstrumentId = Guid.NewGuid(), Symbol = symbol, Name = name, TargetWeight = weight, SortOrder = order, AssetCategories = []
    };

    private static NetWorthCurrencyDto NetWorthOf(string currency, decimal net) => new()
    {
        Currency = currency, Assets = null!, Liabilities = null!, Net = net
    };
}
