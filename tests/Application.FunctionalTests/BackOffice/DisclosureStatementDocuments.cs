extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The disclosure statements the Back Office tests read: version 0 of a firm that has written none, one written version,
/// and the three versions of advice-disclosure §1.1. Every text is invented.</summary>
internal static class DisclosureStatementDocuments
{
    public const string Products = "We give advice on our own model portfolios of listed shares and funds.\n\nWe give no advice on the products of another provider.";
    public const string Limits = "We give no advice on insurance, loans, KiwiSaver funds or property.";
    public const string Fees = "We charge no fee for the advice itself.";
    public const string NewFees = "We charge no fee for the advice itself. The rate on the first $500,000 rises on 1 April 2027.";
    public const string Conflicts = "We earn our advisory fee only on money that is held with us.";
    public const string Complaints = "Tell your adviser, or write to complaints@firm.example.";
    public const string Duties = "We and our advisers must put your interests first.";
    public const string FeesNote = "Our advisory fee on the first $500,000 rises from 1.00 % to 1.10 % a year from 1 April 2027.";

    private static readonly DateTimeOffset FirstWrittenAt = new(2026, 12, 21, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SecondWrittenAt = new(2027, 3, 10, 1, 50, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ThirdWrittenAt = new(2027, 3, 10, 2, 15, 0, TimeSpan.Zero);

    private static readonly DisclosureVersionItem[] Versions =
    [
        new(3, ThirdWrittenAt, [], null),
        new(2, SecondWrittenAt, ["Fees"], FeesNote),
        new(1, FirstWrittenAt, ["Products", "Limits", "Fees", "Conflicts", "Complaints", "Duties"], null)
    ];

    /// <summary>A firm that has written none.</summary>
    public static DisclosureStatementItem None() => new(
        0, null, null, Sections(null, null, null, null, null, null).Select(row => row with { ChangedIn = null }).ToList(), [], []);

    /// <summary>A firm with one version and no advisory fee schedule.</summary>
    public static DisclosureStatementItem First() => Version(1) with { AdvisoryFeeSchedules = [], Versions = [Versions[2]] };

    /// <summary>The current statement of a firm with three versions: version 3, which corrected a spelling.</summary>
    public static DisclosureStatementItem Third() => Version(3) with
    {
        AdvisoryFeeSchedules =
        [
            new DisclosureFeeScheduleItem("NZD", new DateOnly(2026, 1, 18), [new DisclosureFeeBandItem(0m, 1.00m), new DisclosureFeeBandItem(500_000m, 0.75m)]),
            new DisclosureFeeScheduleItem("USD", new DateOnly(2026, 7, 1), [new DisclosureFeeBandItem(0m, 1.25m)])
        ],
        Versions = Versions
    };

    /// <summary>One of the three versions as its own read gives it, with no fee schedule and no list of versions.</summary>
    public static DisclosureStatementItem Version(int number) => number switch
    {
        1 => new(1, FirstWrittenAt, null, Sections(Products, Limits.Replace("KiwiSaver", "Kiwisaver"), Fees, Conflicts, Complaints, Duties)),
        2 => new(2, SecondWrittenAt, FeesNote, Sections(Products, Limits.Replace("KiwiSaver", "Kiwisaver"), NewFees, Conflicts, Complaints, Duties, feesIn: 2)),
        _ => new(3, ThirdWrittenAt, null, Sections(Products, Limits, NewFees, Conflicts, Complaints, Duties, feesIn: 2))
    };

    private static List<DisclosureSectionItem> Sections(
        string? products, string? limits, string? fees, string? conflicts, string? complaints, string? duties, int feesIn = 1) =>
    [
        new("Products", "NatureAndScope", products, 1),
        new("Limits", "NatureAndScope", limits, 1),
        new("Reliability", "NatureAndScope", null, null),
        new("Fees", "NatureAndScope", fees, feesIn),
        new("Conflicts", "NatureAndScope", conflicts, 1),
        new("Complaints", "Advice", complaints, 1),
        new("Duties", "Advice", duties, 1)
    ];
}
