using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Domain.ManagedFunds;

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

/// <summary>A drawing of <see cref="ReportChart"/>, with its size in points.</summary>
public sealed record FundUpdateDrawing(string Svg, double Width, double Height) : FundUpdateBlock;

public sealed record FundUpdateSection(string Title, IReadOnlyList<FundUpdateBlock> Blocks);

/// <summary>Everything a Fund Update prints, in its order.</summary>
public sealed record FundUpdateContent(
    IReadOnlyList<string> FirmBlock, IReadOnlyList<string> Header, IReadOnlyList<FundUpdateSection> Sections, string FooterTitle);

/// <summary>
/// The words of a Fund Update (docs/features/fund-update.md R34 to R38): the ten sections of Schedule 4 clause 55 of the Financial Markets
/// Conduct Regulations 2014 with the sentences of the Regulations. Every number is a field of the figures; none is formed here.
/// </summary>
public static class FundUpdateReport
{
    public const string Title = "Fund Update";

    /// <summary>The width between the margins of an A4 page, in points.</summary>
    public const double PageWidth = 535;

    private const string NotStated = "Not stated";
    private const string NotAvailable = "Not available";

    /// <summary>"Average annual return" fits under the last of this many bars, and under no more: a label that does not fit is not drawn.</summary>
    private const int MostBarsForTheLongLabel = 4;

    public static FundUpdateContent Build(FundUpdateSources sources, DateTimeOffset madeAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var words = new Words(sources);
        return new FundUpdateContent(
            sources.FirmBlock,
            [
                $"{sources.FundName} ({sources.Symbol})",
                $"Scheme: {sources.Settings?.SchemeName ?? NotStated}",
                $"For the quarter ended {Day(sources.Figures.QuarterEnd)}",
                $"Made on {Day(DateOnly.FromDateTime(madeAt.UtcDateTime))} (UTC)"
            ],
            [
                new("What is the purpose of this update?", words.Purpose()),
                new("Description of this fund", words.Description()),
                new("What are the risks of investing?", words.Risks()),
                new("How has the fund performed?", words.Performance()),
                new("What fees are investors charged?", words.Fees()),
                new("Example of how this applies to an investor", words.Example()),
                new("What does the fund invest in?", words.Investments()),
                new("Key personnel", words.KeyPersonnel()),
                new("Further information", words.FurtherInformation()),
                new("Notes", words.Notes())
            ],
            $"{Title}, {sources.FundName}, {Day(sources.Figures.QuarterEnd)}");
    }

    private static string Day(DateOnly day) => day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Percent(decimal value) => value.ToString("F2", CultureInfo.InvariantCulture) + "%";

    private static string PercentOrNone(decimal? value) => value is { } percent ? Percent(percent) : NotAvailable;

    /// <summary>R6: "1 year and 6 months".</summary>
    internal static string Time(int months)
    {
        return $"{Count(months / 12, "year")} and {Count(months % 12, "month")}";

        static string Count(int number, string unit) => $"{number.ToString("N0", CultureInfo.InvariantCulture)} {unit}{(number == 1 ? "" : "s")}";
    }

    /// <summary>The words of portfolio-purpose R4 for a category, with the two that only a fund update has.</summary>
    internal static string TypeWords(FundAssetType type) => type switch
    {
        FundAssetType.CashAndCashEquivalents => "Cash and cash equivalents",
        FundAssetType.NewZealandFixedInterest => "New Zealand fixed interest",
        FundAssetType.InternationalFixedInterest => "International fixed interest",
        FundAssetType.AustralasianEquities => "Australasian equities",
        FundAssetType.InternationalEquities => "International equities",
        FundAssetType.ListedProperty => "Listed property",
        FundAssetType.UnlistedProperty => "Unlisted property",
        FundAssetType.Commodities => "Commodities",
        FundAssetType.Other => "Other",
        FundAssetType.Unknown => "Unknown",
        FundAssetType.DiversifiedFund => "Interest in a diversified fund",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    /// <summary>The sections of one document.</summary>
    private sealed class Words(FundUpdateSources sources)
    {
        private static readonly float[] LabelAndFigure = [3, 1];

        private readonly FundUpdateFigures _figures = sources.Figures;
        private readonly FundUpdateSettings? _settings = sources.Settings;
        private readonly string _firm = sources.FirmBlock[0];
        private readonly string _fund = sources.FundName;
        private readonly string _end = Day(sources.Figures.QuarterEnd);

        private bool HasTax => _figures.AfterTaxStatus == FundReturnTaxStatus.Ok;

        /// <summary>R35: the second sentence is the manager's own statement, printed for a firm that makes it.</summary>
        public IReadOnlyList<FundUpdateBlock> Purpose()
        {
            var sentences = new List<string>
            {
                $"This document tells you how {_fund} has performed and what fees were charged. The document will help you to compare the fund with other funds."
            };
            if (_settings is { PreparedUnderActStated: true })
            {
                sentences.Add($"{_firm} prepared this update in accordance with the Financial Markets Conduct Act 2013.");
            }

            sentences.Add("This information is not audited and may be updated.");
            return [new FundUpdateText(string.Join(' ', sentences))];
        }

        public IReadOnlyList<FundUpdateBlock> Description() =>
        [
            new FundUpdateText(_settings?.Description ?? NotStated),
            new FundUpdateTable(
                null,
                [
                    ["Total value of the fund", $"{ReportChart.AmountText(_figures.TotalValue, 0)} {sources.Currency}"],
                    ["The date the fund started", Day(_figures.StartDate)]
                ],
                LabelAndFigure)
        ];

        /// <summary>R36.</summary>
        public IReadOnlyList<FundUpdateBlock> Risks()
        {
            var category = _figures.StatedRisk?.Category ?? _figures.RiskIndicator.Category;
            var blocks = new List<FundUpdateBlock>
            {
                new FundUpdateSubheading($"Risk indicator for {_fund}"),
                new FundUpdateDrawing(ReportChart.RiskScale(PageWidth, category), PageWidth, ReportChart.RiskScaleHeight)
            };
            if (category is null)
            {
                blocks.Add(new FundUpdateText(NotAvailable));
            }

            var period = _figures switch
            {
                { StatedRisk: not null } => null,
                { RiskIndicator.Basis: RiskIndicatorBasis.FundReturns } => $"the 5 years to {_end}",
                { RiskIndicator.Basis: RiskIndicatorBasis.FundReturnsShort } => $"the {_figures.RiskIndicator.Weeks} weeks to {_end}",
                _ => null
            };
            var data = period is null ? "" : $"The risk indicator is based on the returns data for {period}. ";
            blocks.AddRange(
            [
                new FundUpdateText("The risk indicator is rated from 1 (low) to 7 (high). The rating reflects how much the value of the fund's assets goes up and down. A higher risk generally means higher potential returns over time, but more ups and downs along the way."),
                new FundUpdateText($"To help you clarify your own attitude to risk, you can seek financial advice or work out your risk profile at {_settings?.RiskProfileUrl ?? NotStated}."),
                new FundUpdateText("Note that even the lowest category does not mean a risk-free investment, and there are other risks that are not captured by this rating."),
                new FundUpdateText($"This risk indicator is not a guarantee of a fund's future performance. {data}While risk indicators are usually relatively stable, they do shift from time to time. The risk indicator will continue to be updated in future fund updates."),
                new FundUpdateText("See the product disclosure statement (PDS) for more information about the risks associated with investing in this fund.")
            ]);
            return blocks;
        }

        /// <summary>R37.</summary>
        public IReadOnlyList<FundUpdateBlock> Performance()
        {
            var five = _figures.FiveYears;
            List<FundPeriodReturn?> periods = five is null ? [_figures.PastYear] : [five, _figures.PastYear];
            var blocks = new List<FundUpdateBlock>
            {
                new FundUpdateTable(
                    five is null ? ["", "Past year"] : ["", "Average over past 5 years", "Past year"],
                    [
                        Row("Annual return (after deductions for charges and tax)", period => period.AfterTaxPercent is { } percent ? Percent(percent) : "Not worked out"),
                        Row("Annual return (after deductions for charges but before tax)", period => Percent(period.BeforeTaxPercent)),
                        ["Market index annual return (reflects no deduction for charges and tax)", .. periods.Select(_ => NotAvailable)]
                    ],
                    five is null ? LabelAndFigure : [3, 1, 1], periods.Count),
                new FundUpdateText("No market index is shown. See the notes.")
            };
            if (_figures.YearlyReturns.Count == 0)
            {
                blocks.Add(new FundUpdateText($"{_fund} has not existed for a whole year to 31 March. No annual return graph is shown."));
                return blocks;
            }

            blocks.AddRange(Graph());
            return blocks;

            IReadOnlyList<string> Row(string label, Func<FundPeriodReturn, string> of) =>
                [label, .. periods.Select(period => period is null ? "Not applicable" : of(period))];
        }

        private List<FundUpdateBlock> Graph()
        {
            var (years, since, ten) = (_figures.YearlyReturns, _figures.SinceStart, _figures.LastTenYears);
            var average = ten is not null || since!.Annualised;
            var last = ten is not null ? (ten.AfterTaxPercent, ten.BeforeTaxPercent) : (since!.AfterTaxPercent, since.BeforeTaxPercent);
            var lastLabel = !average ? "Return since start" : years.Count < MostBarsForTheLongLabel ? "Average annual return" : "Average";
            var slots = years.Select(year => new BarSlot(
                    year.YearEnd.Year.ToString(CultureInfo.InvariantCulture), HasTax ? year.AfterTaxPercent : year.BeforeTaxPercent))
                .Append(new BarSlot(lastLabel, HasTax ? last.AfterTaxPercent : last.BeforeTaxPercent))
                .ToList();
            const double height = 125;

            var after = HasTax ? "after fund charges and tax" : "after fund charges and before tax";
            var kind = average ? "average annual return" : "return";
            var blocks = new List<FundUpdateBlock>
            {
                new FundUpdateSubheading("Annual return graph"),
                new FundUpdateDrawing(ReportChart.Bars(new BarChart(PageWidth, height, slots)), PageWidth, height) { WithNext = true },
                new FundUpdateText(ten is not null
                    ? $"This shows the return {after} for each of the last 10 years ending 31 March. The last bar shows the average annual return for the last 10 years, up to {_end}."
                    : $"This shows the return {after} for each year ending 31 March since the fund started. The last bar shows the {kind} since the fund started, up to {_end}.") { WithNext = true },
                new FundUpdateText("Important: This does not tell you how the fund will perform in the future.")
            };
            if (HasTax)
            {
                blocks.Add(new FundUpdateText("Returns in this update are after tax at the highest prescribed investor rate (PIR) of tax for an individual New Zealand resident. Your tax may be lower."));
            }

            return blocks;
        }

        /// <summary>R38.</summary>
        public IReadOnlyList<FundUpdateBlock> Fees()
        {
            var charges = _figures.FundCharges;
            return
            [
                new FundUpdateText(charges.Estimate
                    ? $"Investors in {_fund} are charged fund charges. From {Day(charges.From)} to {Day(charges.To)} these were, as a rate for a year:"
                    : $"Investors in {_fund} are charged fund charges. In the year to {Day(charges.To)} these were:") { WithNext = true },
                new FundUpdateTable(
                    ["", "% of net asset value"],
                    [
                        ["Total fund charges", PercentOrNone(charges.TotalPercent)],
                        ["Which are made up of:", ""],
                        ["Total management and administration charges", PercentOrNone(charges.ManagementAndAdministrationPercent)],
                        ["Including:", ""],
                        ["Manager's basic fee", PercentOrNone(charges.ManagersBasicFeePercent)],
                        ["Other management and administration charges", PercentOrNone(charges.OtherManagementAndAdministrationPercent)],
                        ["Total performance-based fees", PercentOrNone(charges.PerformanceBasedFeesPercent)],
                        ["Other charges", "None"]
                    ],
                    LabelAndFigure),
                new FundUpdateText("Investors are not charged individual action fees for specific actions or decisions, such as applying for or redeeming units."),
                new FundUpdateText($"{_fund} charges no performance-based fees.")
            ];
        }

        /// <summary>R38: a figure below 0 is a loss, and is printed above 0.</summary>
        public IReadOnlyList<FundUpdateBlock> Example()
        {
            var example = _figures.Example;
            var isYear = _figures.PastYear is not null;
            var (start, end, period) = isYear
                ? ("at the start of the year", "At the end of the year", "for the year")
                : ($"on {Day(example.From.AddDays(-1))}", $"On {Day(example.To)}", "for that period");
            var received = example.ReturnAfterCharges < 0m ? "incurred a loss" : "received a return";
            var tax = example.ReturnAfterTax is { } afterTax
                ? $"This gives the investor a {(afterTax < 0m ? "total loss" : "total return")} after tax of {Money(afterTax)} {period}."
                : "No return after tax is worked out. See the notes.";
            return
            [
                new FundUpdateText("Small differences in fees and charges can have a big impact on your investment over the long term."),
                new FundUpdateText(
                    $"An investor had {Money(example.Amount)} in the fund {start} and did not make any further contributions. {end}, the investor {received} after fund charges were deducted of {Money(example.ReturnAfterCharges)} (that is {Percent(Math.Abs(example.ReturnPercent))} of the initial {Money(example.Amount)}). The investor also paid {Money(example.OtherCharges)} in other charges. {tax}")
            ];

            string Money(decimal amount) => $"{ReportChart.AmountText(Math.Abs(amount), 2)} {sources.Currency}";
        }

        public IReadOnlyList<FundUpdateBlock> Investments()
        {
            var blocks = new List<FundUpdateBlock>
            {
                new FundUpdateText("This shows the types of assets that the fund invests in."), new FundUpdateSubheading("Actual investment mix")
            };
            var mix = _figures.ActualMix.Categories.Select(row => (Words: TypeWords((FundAssetType)row.Category), row.Value, row.Percent)).ToList();
            var slices = mix.Where(row => row.Percent > 0m).Select(row => new PieSlice($"{row.Words} {Percent(row.Percent!.Value)}", row.Value)).ToList();
            if (slices.Count > 0)
            {
                const double height = 145;
                blocks.Add(new FundUpdateDrawing(ReportChart.Pie(new PieChart(PageWidth, height, slices)), PageWidth, height));
            }

            blocks.Add(new FundUpdateTable(null, [.. mix.Select(row => (IReadOnlyList<string>)[row.Words, PercentOrNone(row.Percent)])], LabelAndFigure));
            blocks.Add(new FundUpdateSubheading("Target investment mix"));
            blocks.Add(_figures.TargetMix is { } target
                ? new FundUpdateTable(
                    null, [.. target.Rows.Where(row => row.Percent > 0).Select(row => (IReadOnlyList<string>)[TypeWords((FundAssetType)row.Category), Percent(row.Percent)])], LabelAndFigure)
                : new FundUpdateText(NotStated));
            var top = _figures.TopAssets;
            blocks.Add(new FundUpdateSubheading("Top 10 investments"));
            blocks.Add(new FundUpdateTable(
                ["Name", "Type", "Country", "Percentage of net asset value"],
                [
                    .. top.Items.Select(item => (IReadOnlyList<string>)
                    [
                        item.Name, TypeWords(item.Type), item.Instrument is null ? "-" : item.Instrument.Country ?? NotStated,
                        PercentOrNone(item.PercentOfNetAssetValue)
                    ])
                ],
                [3, 2.4f, 1, 1.8f]));
            blocks.Add(new FundUpdateText($"The top {top.Items.Count} investments make up {PercentOrNone(top.TotalPercent)} of the net asset value of the fund."));
            if (_settings?.CurrencyHedging is { } hedging)
            {
                blocks.Add(new FundUpdateText(hedging));
            }

            return blocks;
        }

        /// <summary>R6, R38: the people who are in their position on the quarter end.</summary>
        public IReadOnlyList<FundUpdateBlock> KeyPersonnel()
        {
            var people = (_settings?.KeyPersonnel ?? [])
                .Select(person => (Person: person, Months: person.MonthsInPosition(_figures.QuarterEnd)))
                .Where(row => row.Months is not null)
                .Select(row => (IReadOnlyList<string>)[row.Person.Name, row.Person.Title, Time(row.Months!.Value), Other(row.Person)])
                .ToList();
            return
            [
                people.Count == 0
                    ? new FundUpdateText(NotStated)
                    : new FundUpdateTable(
                        ["Name", "Current position", "Time in current position", "Previous or other position"], people, [1.4f, 1.6f, 1.2f, 2.2f], FigureColumns: 0)
            ];

            static string Other(FundKeyPerson person) => person.OtherTitle is null
                ? "-"
                : $"{person.OtherTitle}, {person.OtherOrganisation}, {Time(person.OtherMonths!.Value)}{(person.OtherIsCurrent == true ? " (current)" : "")}";
        }

        public IReadOnlyList<FundUpdateBlock> FurtherInformation() =>
        [
            new FundUpdateText(
                $"You can also obtain this information, the PDS for {_settings?.SchemeName ?? NotStated}, and some additional information from the offer register at {_settings?.OfferRegisterUrl ?? NotStated}.")
        ];

        /// <summary>R29: the sentence of each note, then the firm's own notes.</summary>
        public IReadOnlyList<FundUpdateBlock> Notes()
        {
            var errors = new Queue<DecidedPricingError>(_figures.PricingErrors);
            var sentences = _figures.Notes.Select(note => Sentence(note, errors)).ToList();
            if (_settings?.Notes is { } own)
            {
                sentences.Add(own);
            }

            return [.. sentences.Select(sentence => new FundUpdateText(sentence))];
        }

        private string Sentence(FundUpdateNote note, Queue<DecidedPricingError> errors)
        {
            var risk = _figures.RiskIndicator;
            switch (note)
            {
                case FundUpdateNote.ReturnsFromUnitPrices:
                    return $"Returns are worked out from the unit prices that {_fund} published. When a period starts or ends on a day with no price, the last price before that day is used.";
                case FundUpdateNote.NoMarketIndex:
                    return $"No market index return is shown. The system that made this document holds no market index for {_fund}.";
                case FundUpdateNote.TaxFrom:
                    return $"{_firm} states that {_fund} is a multi-rate portfolio investment entity (PIE) from {Day(_figures.MultiRatePieFrom!.Value)}. Returns after tax count no tax before that day.";
                case FundUpdateNote.TaxTo:
                    return $"{_firm} states that {_fund} is not a portfolio investment entity after {Day(_figures.MultiRatePieTo!.Value)}. Returns after tax count no tax after that day.";
                case FundUpdateNote.NoTax:
                    return $"{_firm} has not stated that {_fund} is a portfolio investment entity. No return after tax is worked out.";
                case FundUpdateNote.TaxIncomplete:
                    return $"The income of {_figures.IncompleteTaxDays} {(_figures.IncompleteTaxDays == 1 ? "day" : "days")} could not be worked out in full. The tax in the returns after tax leaves out what was missing.";
                case FundUpdateNote.PricingError:
                    var error = errors.Dequeue();
                    return $"The unit price of {Day(error.Date)} was {FundTaxText.Price(error.PublishedPrice)}. {_firm} recorded a pricing error for that day: the correct price was {FundTaxText.Price(error.CorrectPrice)}. Returns in this document use the published price.";
                case FundUpdateNote.ValueIncomplete:
                    return $"Some assets of the fund could not be valued on {_end}. The total value, the investment mix and the largest investments leave them out.";
                case FundUpdateNote.ChargesEstimated:
                    return $"The fund has not existed for a whole year to 31 March. The fund charges are an estimate: the charges from {Day(_figures.FundCharges.From)} to {_end}, as a rate for a year.";
                case FundUpdateNote.ChargesIncomplete:
                    return "On some days of the year the value of the fund left an asset out. The fund charges and the average value are as the fund recorded them on those days.";
                case FundUpdateNote.ChargesOfUnderlyingFunds:
                    return $"The fund charges are the management fee and the expenses that {_fund} recorded. The charges inside a fund that {_fund} invests in are not included.";
                case FundUpdateNote.RiskShortHistory:
                    return $"The risk indicator is based on the returns of {_fund} for the {risk.Weeks} weeks to {_end}. The fund has fewer than five years of returns, and no market index return was used for the rest. The indicator may be a less reliable guide to how much the value of the fund may go up and down.";
                case FundUpdateNote.RiskNotAvailable:
                    return $"{_fund} has less than one year of weekly returns. No risk indicator is worked out.";
                case FundUpdateNote.RiskStated:
                    return $"{_firm} worked out the risk indicator itself: {_figures.StatedRisk!.Basis}";
                case FundUpdateNote.MixUnknown:
                    return $"\"Unknown\" is an asset that {_firm} has not put into a category: {string.Join(", ", _figures.ActualMix.Uncategorised)}.";
                case FundUpdateNote.MixOther:
                    return $"\"Other\" is: {OtherWords()}.";
                case FundUpdateNote.Country:
                    return $"The country of an investment is where its issuer is resident for tax, as {_firm} recorded it.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(note), note, null);
            }
        }

        private string OtherWords()
        {
            const string owed = "money that the fund is owed and has not been paid";
            var notes = string.Join("; ", _figures.ActualMix.OtherNotes);
            return (notes.Length > 0, _figures.ActualMix.HasAmountOwed) switch
            {
                (true, true) => $"{notes}; and {owed}",
                (true, false) => notes,
                _ => owed
            };
        }
    }
}
