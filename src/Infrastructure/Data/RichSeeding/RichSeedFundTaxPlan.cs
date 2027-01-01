using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>A rate that a unit holder told the firm, and the day they told it.</summary>
public readonly record struct PlannedRateNotice(decimal RatePercent, DateOnly NotifiedOn);

/// <summary>A Customer whom the seed adds as a unit holder of the seeded fund. <paramref name="IrdNumber"/> is the number that is
/// stored, and <paramref name="RatePercent"/> the rate of their first notice; none for a Customer without one.</summary>
public sealed record PlannedFundInvestor(PlannedCustomer Customer, string? IrdNumber, decimal? RatePercent);

/// <summary>
/// Rich-seed-fund-tax R4 to R12 (docs/features/rich-seed-fund-tax.md): what the seed decides about the tax and the limits of the seeded
/// fund before it writes anything. Every name is invented, and every IRD number is an example that Inland Revenue publishes.
/// </summary>
public static class RichSeedFundTaxPlan
{
    /// <summary>R8: the IRD number of the fund.</summary>
    public const string FundIrdNumber = "136410132";

    /// <summary>The fund is set up this many days before it starts (adviser-portal-managed-funds S2).</summary>
    public const int SetUpDaysBeforeStart = 7;

    /// <summary>R10: the Customer of rich-demo-seed R10 to sign in as, who holds units at every scale.</summary>
    public const string SignInEmail = "rich-customer-02@localhost";

    private const int NoticeDaysBeforeStart = 10;
    private const int SecondNoticeDaysBeforeRun = 5;

    /// <summary>R9: the one investor who tells the firm a second rate.</summary>
    private const string SecondNoticeEmail = "rich-investor-09@localhost";

    /// <summary>R4: none of them is a name of rich-demo-seed R11.</summary>
    private static readonly string[] Names =
    [
        "Alice Moreton", "Ben Hargreave", "Carla Whitcombe", "Daniel Ashworth", "Eseta Leota", "Farid Nazari", "Gemma Holloway",
        "Hugo Lindqvist", "Ines Carvalho", "Jonah Pritchard", "Kiri Waaka", "Lewis Drummond", "Manaia Hohepa", "Nadia Petrov",
        "Owen Fairbrother", "Petra Novak", "Quentin Marlow", "Rosa Delgado", "Samuel Okafor", "Tessa Brightwell"
    ];

    /// <summary>R9: the numbers of the unit holders, taken in turn: an invented number that passes the check could be the number of a
    /// real person.</summary>
    public static IReadOnlyList<string> CustomerIrdNumbers { get; } = ["49091850", "35901981", "49098576"];

    /// <summary>R4, R9: the twenty Customers, at every scale.</summary>
    public static IReadOnlyList<PlannedFundInvestor> Investors { get; } = [.. Names.Select((name, index) => InvestorOf(index + 1, name))];

    /// <summary>R9: the notices of <paramref name="investor"/> for a fund that starts on <paramref name="start"/>.</summary>
    public static IReadOnlyList<PlannedRateNotice> NoticesOf(PlannedFundInvestor investor, DateOnly start, DateOnly runDay)
    {
        ArgumentNullException.ThrowIfNull(investor);
        if (investor.RatePercent is not { } rate)
        {
            return [];
        }

        var first = new PlannedRateNotice(rate, FirstNoticeDay(start));
        return investor.Customer.Email == SecondNoticeEmail
            ? [first, new PlannedRateNotice(PrescribedInvestorRates.Mid, runDay.AddDays(-SecondNoticeDaysBeforeRun))]
            : [first];
    }

    /// <summary>R9, R10: the day on which the unit holders told the firm their rates.</summary>
    public static DateOnly FirstNoticeDay(DateOnly start) => start.AddDays(-NoticeDaysBeforeStart);

    /// <summary>R11: the first target investment mix of the fund, with a range for each category.</summary>
    public static IReadOnlyList<TargetMixRowInput> TargetMix { get; } =
    [
        new(AssetCategory.AustralasianEquities, 50m, 30m, 70m),
        new(AssetCategory.InternationalEquities, 40m, 20m, 60m),
        new(AssetCategory.CashAndCashEquivalents, 10m, 0m, 25m)
    ];

    /// <summary>R12: the last day of each valuation run before the period close, in order: each quarter end of the past of the fund, so that
    /// the next run applies the quarter that a run works out last, and then the last final day.</summary>
    public static IReadOnlyList<DateOnly> RunsThrough(DateOnly runDay)
    {
        var (day, last) = (RichSeedManagedFund.StartDay(runDay), ValuationRules.LastFinalDay(runDay));
        var through = new List<DateOnly>();
        for (var end = FundTaxRules.QuarterOf(day).To; end < last; end = FundTaxRules.QuarterOf(end.AddDays(1)).To)
        {
            through.Add(end);
        }

        through.Add(last);
        return through;
    }

    /// <summary>R7: the tax settings of <paramref name="fund"/> from its start day, as they were stated on its set-up day. No command takes
    /// a day that is not after today.</summary>
    public static FundTaxSettings SettingsOf(ManagedFund fund, int statedByUserId)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var setUpDay = fund.StartDate.AddDays(-SetUpDaysBeforeStart);
        return FundTaxSettings.State(fund, fund.StartDate, statedByUserId, setUpDay, RichSeedManagedFund.SetUpTime(fund.StartDate));
    }

    private static PlannedFundInvestor InvestorOf(int number, string name)
    {
        var (residency, held, stored, rate) = TaxDetailsOf(number);
        return new PlannedFundInvestor(
            new PlannedCustomer(
                name, $"rich-investor-{number:00}@localhost", RichSeed.MarkerEmail, Disabled: false, new PlannedTaxProfile(residency, held, null)),
            stored ? CustomerIrdNumbers[(number - 1) % CustomerIrdNumbers.Count] : null,
            rate);
    }

    /// <summary>R9: the table of the tax details.</summary>
    private static (TaxResidency Residency, bool IrdNumberHeld, bool IrdNumberStored, decimal? RatePercent) TaxDetailsOf(int number) => number switch
    {
        <= 4 => (TaxResidency.NewZealand, true, true, PrescribedInvestorRates.Low),
        <= 8 => (TaxResidency.NewZealand, true, true, PrescribedInvestorRates.Mid),
        <= 12 => (TaxResidency.NewZealand, true, true, PrescribedInvestorRates.Top),
        <= 15 => (TaxResidency.NewZealand, true, true, null),
        <= 17 => (TaxResidency.NewZealand, true, false, PrescribedInvestorRates.Mid),
        <= 19 => (TaxResidency.NewZealand, false, false, null),
        _ => (TaxResidency.Overseas, false, false, null)
    };
}
