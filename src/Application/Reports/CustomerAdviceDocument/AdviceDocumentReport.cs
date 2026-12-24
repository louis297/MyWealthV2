using System.Globalization;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>
/// Builds the content of an advice document from what was read (advice-document R19 to R29, goal-projections R35). It forms no figure and adds no word
/// of its own about the advice: it prints what a person wrote and what the give kept (R17, R41).
/// </summary>
public static class AdviceDocumentReport
{
    public const string Title = "Advice Document";

    public const string NoProfileSentence = "No risk profile was recorded for you when this advice was given.";

    public static AdviceDocumentContent Build(AdviceDocumentSources sources, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var page = new Page(sources);
        var reference = AdviceDocuments.ReferenceOf(sources.Record.Id);
        var parts = new List<AdviceDocumentPart>
        {
            new("What this advice covers", page.Scope()),
            new("What we recommend", page.Recommendations()),
            new("Other advice", Texts(sources.Record.OtherAdvice)),
            new("What this advice rests on", page.RestsOn()),
            new("What this may lead to", page.Projections()),
            new("What it costs", page.Costs()),
            new($"About {page.Firm}", page.AboutTheFirm()),
            new("About this document", page.AboutTheDocument())
        };
        return new AdviceDocumentContent(
            page.FirmBlock(),
            Title,
            sources.Record.Title,
            page.Header(reference, generatedAt),
            parts.Where(part => part.Blocks.Count > 0).ToList(),
            sources.CustomerName,
            $"{Title} {reference}");
    }

    private sealed class Page(AdviceDocumentSources sources)
    {
        private AdviceRecordDto Record => sources.Record;

        private AdviceGivenDto Given => sources.Record.Given!;

        /// <summary>The first line of the firm block (customer-statement R31).</summary>
        public string Firm => sources.FirmDetails.Name ?? sources.TenantName;

        public List<string> FirmBlock() =>
            [Firm, .. sources.FirmDetails.AddressLines, .. new[] { sources.FirmDetails.Contact, sources.FirmDetails.Note }.OfType<string>()];

        /// <summary>R19.</summary>
        public List<string> Header(string reference, DateTimeOffset generatedAt) =>
        [
            $"For: {sources.CustomerName}",
            $"Given on {Day(Given.On)}, {ChannelWords(Given.Channel)}, by {Given.By.Name}",
            $"Your adviser: {Given.Adviser.Name}",
            $"Reference: {reference}",
            $"Generated: {Instant(generatedAt)} (UTC)"
        ];

        /// <summary>R20.</summary>
        public List<AdviceDocumentBlock> Scope()
        {
            var blocks = Texts(Record.Scope?.Text);
            Under(blocks, "What it does not cover", Record.Scope?.Limits);
            if (Record.Scope?.ExplainedOn is { } explainedOn)
            {
                blocks.Add(new AdviceDocumentText($"We explained this to you on {Day(explainedOn)}.", Apart: true));
            }

            if (sources.ReplacedIsRead && Record.Replaces is { GivenOn: { } earlier } replaced)
            {
                blocks.Add(new AdviceDocumentHeading("What this changes"));
                blocks.Add(new AdviceDocumentText($"This advice replaces our advice \"{replaced.Title}\" of {Day(earlier)}."));
                blocks.AddRange(Texts(Record.ChangeFromEarlier));
            }

            return blocks;
        }

        /// <summary>R21.</summary>
        public List<AdviceDocumentBlock> Recommendations() =>
            Record.Recommendations.SelectMany((row, index) => Recommendation(row, index + 1)).ToList();

        private List<AdviceDocumentBlock> Recommendation(AdviceRecommendationDto row, int number)
        {
            var blocks = new List<AdviceDocumentBlock> { new AdviceDocumentHeading($"{number}. {FirstLine(row)}") };
            if (row.Portfolio is { } portfolio)
            {
                blocks.AddRange(PortfolioAsItWas(portfolio));
            }

            blocks.AddRange(Match(row));
            Under(blocks, "Why we recommend this", row.Reasons);
            Under(blocks, "What it may bring", row.Benefits);
            Under(blocks, "What can go wrong", row.Risks);
            Under(blocks, "What else we looked at", row.Alternatives);
            Under(blocks, "What changes for you", row.WhatChanges);
            var goals = row.Goals.Select(goal => goal.Name).OfType<string>().ToList();
            if (goals.Count > 0)
            {
                blocks.Add(new AdviceDocumentText($"The goals this serves: {string.Join(", ", goals)}", Apart: true));
            }

            return blocks;
        }

        private static string FirstLine(AdviceRecommendationDto row)
        {
            var account = row.Account is { } named ? $"{named.Name} ({named.Currency})" : "A new account";
            var (portfolio, held) = (row.Portfolio?.Name, row.HeldPortfolio?.Name);
            return Enum.Parse<AdviceAction>(row.Action) switch
            {
                AdviceAction.Assign => $"{account}: put this account into the portfolio {portfolio}.",
                AdviceAction.Keep => $"{account}: keep the portfolio the account has, {held}.",
                AdviceAction.Change => $"{account}: change the account to this portfolio, {portfolio}. The account had {held}.",
                AdviceAction.Remove => $"{account}: take the portfolio off the account, {held}.",
                _ => throw new ArgumentOutOfRangeException(nameof(row), row.Action, null)
            };
        }

        private IEnumerable<AdviceDocumentBlock> PortfolioAsItWas(AdvicePortfolioDto portfolio)
        {
            yield return new AdviceDocumentLabel($"The portfolio as it was on {Day(Given.On)}");
            foreach (var text in Texts(portfolio.Description).Concat(Texts(portfolio.Objective)))
            {
                yield return text;
            }

            yield return new AdviceDocumentTable(
                [new("Symbol", 2), new("Name", 6), new("Weight", 2, Figures: true)],
                portfolio.Lines.OrderBy(line => line.SortOrder)
                    .Select(line => (IReadOnlyList<string>)[line.Symbol, line.Name, Percent(line.TargetWeight)]).ToList());

            var mix = portfolio.AssetMix.Categories
                .Select(share => (IReadOnlyList<string>)[CategoryWords(share.Category), Percent(share.Share)]).ToList();
            if (portfolio.AssetMix.NotCategorised > 0m)
            {
                mix.Add(["Not categorised", Percent(portfolio.AssetMix.NotCategorised)]);
            }

            yield return new AdviceDocumentTable([new("Kind of asset", 8), new("Share", 2, Figures: true)], mix);
            if (portfolio.AssetMix.GrowthShare is { } growth)
            {
                yield return new AdviceDocumentText($"Growth share: {Percent(growth)}");
            }
        }

        /// <summary>R22: one sentence in plain text, whatever the match, and the firm's own reason after it where one is asked for. A record
        /// that was given before a reason was asked for with <c>NotStated</c> has none.</summary>
        private IEnumerable<AdviceDocumentBlock> Match(AdviceRecommendationDto row)
        {
            if (row.ProfileMatch is null)
            {
                yield break;
            }

            var profile = Record.RiskProfile?.Profile;
            switch (Enum.Parse<ProfileMatch>(row.ProfileMatch))
            {
                case ProfileMatch.Named:
                    yield return new AdviceDocumentText($"Our firm lists this portfolio for your risk profile ({profile}).");
                    break;
                case ProfileMatch.NotNamed:
                    yield return new AdviceDocumentText(
                        $"Our firm does not list this portfolio for your risk profile ({profile}). Our reason for recommending it to you:");
                    foreach (var reason in Texts(row.DepartureReason))
                    {
                        yield return reason;
                    }

                    break;
                case ProfileMatch.NotStated when row.DepartureReason is null:
                    yield return new AdviceDocumentText("Our firm lists no risk profile for this portfolio.");
                    break;
                case ProfileMatch.NotStated:
                    yield return new AdviceDocumentText(
                        "Our firm lists no risk profile for this portfolio. Our reason for recommending it to you:");
                    foreach (var reason in Texts(row.DepartureReason))
                    {
                        yield return reason;
                    }

                    break;
                case ProfileMatch.NoProfile:
                    yield return new AdviceDocumentText(NoProfileSentence);
                    break;
            }
        }

        /// <summary>R24.</summary>
        public List<AdviceDocumentBlock> RestsOn()
        {
            var blocks = new List<AdviceDocumentBlock> { new AdviceDocumentHeading("What you told us") };
            if (sources.FactFind is { } told)
            {
                blocks.AddRange(WhatYouToldUs(told));
            }
            else
            {
                blocks.Add(new AdviceDocumentText("This advice rests on no record of your financial situation and goals."));
            }

            blocks.Add(new AdviceDocumentHeading("Your risk profile"));
            if (Record.RiskProfile is { } profile)
            {
                blocks.Add(new AdviceDocumentText(profile.Profile));
                blocks.AddRange(Texts(profile.ProfileDescription));
                blocks.Add(new AdviceDocumentText($"From the answers you gave on {Day(profile.StatedOn)}."));
            }
            else
            {
                blocks.Add(new AdviceDocumentText(NoProfileSentence));
            }

            blocks.AddRange(WhatYouHold());
            return blocks;
        }

        private IEnumerable<AdviceDocumentBlock> WhatYouToldUs(FactFindVersionDto told)
        {
            yield return new AdviceDocumentText($"As you told us; version {told.Version}.");
            if (told.Situation is { } situation)
            {
                foreach (var block in Situation(situation, told.Totals))
                {
                    yield return block;
                }
            }

            foreach (var (label, part) in new[] { ("What you need", told.Needs), ("What you have invested in before", told.Experience) })
            {
                if (part is not null)
                {
                    yield return new AdviceDocumentLabel(label);
                    yield return ToldOn(part.StatedOn);
                    yield return new AdviceDocumentText(part.Text);
                }
            }

            if (told.Goals is { } goals)
            {
                yield return new AdviceDocumentLabel("Your goals");
                yield return ToldOn(goals.StatedOn);
                yield return new AdviceDocumentTable(
                    [
                        new("Goal", 4), new("How much it matters", 2), new("Amount in today's money", 3, Figures: true),
                        new("By", 1.5f, Figures: true)
                    ],
                    goals.Items.Select(goal => (IReadOnlyList<string>)
                    [
                        goal.Name, ImportanceWords(goal.Importance),
                        goal.Amount is { } amount ? Amount(amount.Amount, amount.Currency) : "",
                        goal.TargetDate is { } by ? Day(by) : ""
                    ]).ToList());
            }

            // The parts as they were when the advice was given: a given record keeps its version of the fact find.
            if (Record.FactFind is { Missing.Count: > 0 } factFind)
            {
                yield return new AdviceDocumentText(
                    $"Not recorded when this advice was given: {string.Join(", ", factFind.Missing.Select(PartWords))}");
            }
        }

        private IEnumerable<AdviceDocumentBlock> Situation(FactFindSituationDto situation, IReadOnlyList<FactFindTotalDto> totals)
        {
            yield return new AdviceDocumentLabel("Your financial situation");
            yield return ToldOn(situation.StatedOn);
            if (situation.Lines.Count > 0)
            {
                yield return new AdviceDocumentTable(
                    [new("Kind", 3), new("Name", 4), new("Amount", 3, Figures: true)],
                    situation.Lines.Select(line => (IReadOnlyList<string>)
                        [KindWords(line.Kind), line.Name, Amount(line.Amount, line.Currency)]).ToList());
                yield return new AdviceDocumentTable(
                    [
                        new("Together", 1.6f), new("Income (a year)", 2, Figures: true), new("Spending (a year)", 2, Figures: true),
                        new("What you own", 2, Figures: true), new("What you owe", 2, Figures: true)
                    ],
                    totals.Select(total => (IReadOnlyList<string>)
                    [
                        total.Currency, Figure(total.Income, total.Currency), Figure(total.Spending, total.Currency),
                        Figure(total.Assets, total.Currency), Figure(total.Debts, total.Currency)
                    ]).ToList());
            }

            if (situation.SavingsPerYear is { } savings)
            {
                yield return new AdviceDocumentText($"You can put aside in a year: {Amount(savings.Amount, savings.Currency)}");
            }

            foreach (var note in Texts(situation.Note))
            {
                yield return note;
            }
        }

        private IEnumerable<AdviceDocumentBlock> WhatYouHold()
        {
            if (Record.NetWorth is not { Currencies.Count: > 0 } netWorth)
            {
                yield break;
            }

            yield return new AdviceDocumentHeading($"What you hold, as the platform recorded it at {Instant(netWorth.AsOf)} (UTC)");
            yield return new AdviceDocumentText($"Together: {Amount(netWorth.Folded.Total, netWorth.Folded.Currency)}");
            yield return new AdviceDocumentTable(
                [new("Currency", 7), new("Amount", 3, Figures: true)],
                netWorth.Currencies.Select(row => (IReadOnlyList<string>)[row.Currency, Amount(row.Net, row.Currency)]).ToList());
            if (!netWorth.Folded.Complete)
            {
                yield return new AdviceDocumentText($"Not everything could be converted to {netWorth.Folded.Currency}.");
            }
        }

        /// <summary>Goal-projections R35: each projection as the give kept it, with what it was worked out from.</summary>
        public List<AdviceDocumentBlock> Projections()
        {
            if (Record.Projections.Count == 0)
            {
                return [];
            }

            var blocks = new List<AdviceDocumentBlock>
            {
                new AdviceDocumentText(
                    "These are estimates, not promises. They show what the money named below may come to if every assumption holds.")
            };
            var oneVersion = Record.Projections.Select(row => row.Result!.Assumptions.Version).Distinct().Count() == 1;
            foreach (var row in Record.Projections)
            {
                blocks.AddRange(Projection(row, row.Result!));
                if (!oneVersion || row == Record.Projections[^1])
                {
                    blocks.Add(new AdviceDocumentText(
                        $"The assumptions are those of {Firm}, version {row.Result!.Assumptions.Version}.", Apart: true));
                    blocks.AddRange(Texts(row.Result.Assumptions.Basis));
                }
            }

            blocks.Add(new AdviceDocumentText(
                $"An assumed return is after fees and tax, as {Firm} estimates them. No fee and no tax is taken off beside it.",
                Apart: true));
            blocks.Add(new AdviceDocumentText(
                "The estimates count only the money named above. They take no account of other savings or income you may have or be "
                + "entitled to, such as New Zealand Superannuation."));
            blocks.Add(new AdviceDocumentText(
                "The assumptions are about the future: what returns and prices will do, and that the amounts shown are added each "
                + "year. What happens will differ, and the result may be much lower or higher."));
            return blocks;
        }

        private IEnumerable<AdviceDocumentBlock> Projection(GoalProjectionDto row, GoalProjectionResultDto result)
        {
            yield return new AdviceDocumentHeading($"{row.Goal.Name}, by {Day(row.Goal.TargetDate!.Value)}");
            yield return new AdviceDocumentText($"About {Estimate(result.Projected, row.Currency)} on that day, in today's money.");
            if (result.Weekly is { } weekly)
            {
                yield return new AdviceDocumentText(
                    $"Spent over {row.SpendingYears} {(row.SpendingYears == 1 ? "year" : "years")} from then, that would be about "
                    + $"{Estimate(weekly, row.Currency)} a week, in today's money.");
            }

            if (Compared(row, result) is { } compared)
            {
                yield return new AdviceDocumentText(compared);
            }

            yield return new AdviceDocumentText($"Worked out on {Day(result.AsOf)} from:", Apart: true);
            yield return new AdviceDocumentTable(
                [new("Counted or assumed", 5), new("Figure", 5, Figures: true)], WorkedOutFrom(row, result).ToList());
        }

        private string? Compared(GoalProjectionDto row, GoalProjectionResultDto result)
        {
            var comparison = Enum.Parse<ProjectionComparison>(result.Comparison);
            if (comparison == ProjectionComparison.NoAmount)
            {
                return null;
            }

            var amount = row.Goal.Amount!;
            if (comparison == ProjectionComparison.OtherCurrency)
            {
                return $"You gave the amount of this goal in {amount.Currency}. It is not compared with this estimate.";
            }

            var needs = $"You told us this goal needs {Amount(amount.Amount, amount.Currency)} in today's money. The estimate";
            return result.Difference!.Value switch
            {
                0m => $"{needs} equals that.",
                < 0m and var below => $"{needs} is {Amount(-below, row.Currency)} below that.",
                var above => $"{needs} is {Amount(above, row.Currency)} above that."
            };
        }

        private IEnumerable<IReadOnlyList<string>> WorkedOutFrom(GoalProjectionDto row, GoalProjectionResultDto result)
        {
            foreach (var account in row.Accounts)
            {
                var value = Amount(account.Value, row.Currency);
                yield return
                [
                    $"In the account {account.Name}",
                    account.Complete ? value : $"{value}\nThis leaves out holdings that had no price on that day."
                ];
            }

            if (row.OtherAmount is > 0m and var other)
            {
                yield return ["Other money you count for this goal", Amount(other, row.Currency)];
            }

            yield return ["Starting amount", Amount(result.StartingAmount, row.Currency)];
            var assumptions = result.Assumptions;
            if (row.ContributionPerYear is > 0m and var added)
            {
                yield return
                [
                    "Added each year",
                    $"{Amount(added, row.Currency)}, rising by {Percent(assumptions.ContributionGrowthPercent)} a year"
                ];
            }

            yield return ["Years", result.Years.ToString(CultureInfo.InvariantCulture)];
            yield return
            [
                "Assumed return",
                $"{Percent(assumptions.ReturnPercent)} a year, the return {Firm} assumes for the risk profile {row.ReturnProfile}"
            ];
            yield return ["Assumed inflation", $"{Percent(assumptions.InflationPercent)} a year"];
            if (result.Weekly is not null)
            {
                yield return ["Assumed return while the money is spent", $"{Percent(assumptions.SpendingReturnPercent)} a year"];
            }
        }

        /// <summary>Goal-projections R35: a rounded figure, with no decimal places: they would read as more exact than an estimate
        /// is.</summary>
        private static string Estimate(decimal value, string currency) => $"{ReportChart.AmountText(value, 0)} {currency}";

        /// <summary>R25.</summary>
        public List<AdviceDocumentBlock> Costs()
        {
            if (sources.AdvisoryFees.Count == 0 && sources.TradeFees.Count == 0)
            {
                return [];
            }

            var blocks = new List<AdviceDocumentBlock> { new AdviceDocumentText($"The fees of {Firm} on {Day(Given.On)}.") };
            if (sources.AdvisoryFees.Count > 0)
            {
                blocks.Add(new AdviceDocumentHeading("Advisory fee, a year, on the value of an account"));
                blocks.AddRange(sources.AdvisoryFees.Select(fees => Bands(fees.Currency, fees.Bands)));
            }

            if (sources.TradeFees.Count > 0)
            {
                blocks.Add(new AdviceDocumentHeading("Fee on a trade"));
                foreach (var fees in sources.TradeFees)
                {
                    blocks.Add(Bands(fees.Currency, fees.Bands));
                    if (fees.Minimum > 0m)
                    {
                        blocks.Add(new AdviceDocumentText($"At least {Amount(fees.Minimum, fees.Currency)}"));
                    }

                    if (fees.Cap is { } cap)
                    {
                        blocks.Add(new AdviceDocumentText($"At most {Amount(cap, fees.Currency)}"));
                    }
                }
            }

            blocks.Add(new AdviceDocumentText(
                "The fees can change. The fees that apply to an account are shown on its page.", Apart: true));
            return blocks;
        }

        private AdviceDocumentTable Bands(string currency, IReadOnlyList<Fees.TradeSchedules.FeeBandDto> bands) => new(
            [new(currency, 7), new("Rate", 3, Figures: true)],
            bands.Select(band => (IReadOnlyList<string>)[$"From {Amount(band.From, currency)}", Percent(band.RatePercent)]).ToList());

        /// <summary>R27: a part of its own, with headings of the size of every other part.</summary>
        public List<AdviceDocumentBlock> AboutTheFirm()
        {
            var blocks = new List<AdviceDocumentBlock>();
            if (sources.Adviser is { } adviser)
            {
                if (adviser.FinancialAdviser)
                {
                    blocks.Add(new AdviceDocumentText($"{adviser.Name} is a financial adviser and gives advice on behalf of {Firm}."));
                }

                Under(blocks, "Reliability events", adviser.Reliability);
            }

            if (sources.Statement is { Sections.Count: > 0 } statement)
            {
                foreach (var section in statement.Sections.OrderBy(section => section.Section))
                {
                    Under(blocks, SectionWords(section.Section), section.Text);
                }

                blocks.Add(new AdviceDocumentText(
                    $"This is the disclosure statement of {Firm}, version {statement.Version}.", Apart: true));
            }

            return blocks;
        }

        /// <summary>R28.</summary>
        public List<AdviceDocumentBlock> AboutTheDocument() =>
        [
            new AdviceDocumentText($"This is a record of the advice {Firm} gave you on {Day(Given.On)}. It is not new advice."),
            new AdviceDocumentText(
                $"The words of the advice are those of {Firm} and of the person who gave it. The figures about you are what {Firm} recorded."),
            new AdviceDocumentText(
                $"Check that what this document says about you is right. If it is not, or if you do not understand a part of it, tell {Firm}."),
            .. Texts(sources.FirmDetails.Contact),
            new AdviceDocumentText("You decide whether to follow this advice. Tell your adviser what you decide."),
            new AdviceDocumentText($"Every date is a UTC date, except the days that you or {Firm} stated.")
        ];

        private static AdviceDocumentText ToldOn(DateOnly day) => new($"You told us on {Day(day)}.");

        /// <summary>Reports §9.3: an amount with the decimal places of its currency.</summary>
        private string Amount(decimal value, string currency) => $"{Figure(value, currency)} {currency}";

        private string Figure(decimal value, string currency) =>
            ReportChart.AmountText(value, sources.DecimalPlaces.TryGetValue(currency, out var places) ? places : 2);
    }

    private static List<AdviceDocumentBlock> Texts(string? text) => text is null ? [] : [new AdviceDocumentText(text)];

    /// <summary>Adds <paramref name="text"/> under its heading, or nothing when it is not set.</summary>
    private static void Under(List<AdviceDocumentBlock> blocks, string heading, string? text)
    {
        if (text is not null)
        {
            blocks.Add(new AdviceDocumentHeading(heading));
            blocks.Add(new AdviceDocumentText(text));
        }
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>A stored percentage as it is, without trailing zeros.</summary>
    private static string Percent(decimal value) => $"{value.ToString("0.########", CultureInfo.InvariantCulture)} %";

    // customer-portal-advice, "Dates and words": the words the Customer reads in the portal.
    private static string ChannelWords(string channel) => Enum.Parse<AdviceChannel>(channel) switch
    {
        AdviceChannel.InPerson => "in person",
        AdviceChannel.Phone => "by phone",
        AdviceChannel.VideoCall => "by video call",
        AdviceChannel.Email => "by email",
        AdviceChannel.Post => "by post",
        AdviceChannel.Other => "another way",
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null)
    };

    private static string KindWords(string kind) => Enum.Parse<FactFindLineKind>(kind) switch
    {
        FactFindLineKind.Income => "Income (a year)",
        FactFindLineKind.Spending => "Spending (a year)",
        FactFindLineKind.Asset => "Something you own",
        FactFindLineKind.Debt => "Something you owe",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    private static string ImportanceWords(string importance) => Enum.Parse<GoalImportance>(importance) switch
    {
        GoalImportance.Essential => "Essential",
        GoalImportance.Important => "Important",
        GoalImportance.NiceToHave => "Nice to have",
        _ => throw new ArgumentOutOfRangeException(nameof(importance), importance, null)
    };

    private static string PartWords(string part) => Enum.Parse<FactFindPart>(part) switch
    {
        FactFindPart.FinancialSituation => "your financial situation",
        FactFindPart.Needs => "what you need",
        FactFindPart.Goals => "your goals",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    };

    private static string CategoryWords(string category) => Enum.Parse<AssetCategory>(category) switch
    {
        AssetCategory.CashAndCashEquivalents => "Cash and cash equivalents",
        AssetCategory.NewZealandFixedInterest => "New Zealand fixed interest",
        AssetCategory.InternationalFixedInterest => "International fixed interest",
        AssetCategory.AustralasianEquities => "Australasian equities",
        AssetCategory.InternationalEquities => "International equities",
        AssetCategory.ListedProperty => "Listed property",
        AssetCategory.UnlistedProperty => "Unlisted property",
        AssetCategory.Commodities => "Commodities",
        AssetCategory.Other => "Other",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    private static string SectionWords(DisclosureSection section) => section switch
    {
        DisclosureSection.Products => "What we give advice on",
        DisclosureSection.Limits => "The limits of our advice",
        DisclosureSection.Reliability => "Reliability events",
        DisclosureSection.Fees => "Fees for advice",
        DisclosureSection.Conflicts => "Conflicts of interest and incentives",
        DisclosureSection.Complaints => "Complaints",
        DisclosureSection.Duties => "Our duties",
        _ => throw new ArgumentOutOfRangeException(nameof(section), section, null)
    };
}
