using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.FundPricingError;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.UnitTests.Reports.FundPricingError;

/// <summary>Fund-pricing-errors R40 (docs/features/fund-pricing-errors.md): the words and the figures of a Pricing Error Report, on the
/// error of §1.1.</summary>
public class PricingErrorReportContentTests
{
    private const string Cause = "KORU consolidated 10 for 1 with the ex date 8 June. The consolidation was entered on 11 June.";

    private static readonly DateTimeOffset GeneratedAt = new(2027, 6, 25, 10, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(int day, int hour) => new(2027, 6, day, hour, 0, 0, TimeSpan.Zero);

    /// <summary>§1.1 on Friday 06-25: applied, the firm's payment received, everything settled.</summary>
    private static PricingErrorReportSources Applied() => new(
        ["Demo Wealth Limited", "1 Example Street"],
        "North Balanced Fund",
        "NBF",
        "Example Trustees Limited",
        "NZD",
        2,
        4,
        PricingErrorStatus.Applied,
        true,
        Cause,
        new DateOnly(2027, 6, 21),
        [
            new PricingErrorReportDay(new DateOnly(2027, 6, 8), 4, 1.1059m, 1.1005m, 0.49m, 1_107_560m, 1_102_160m, 0.30m, true, 0.14794521m),
            new PricingErrorReportDay(new DateOnly(2027, 6, 9), 4, 1.1078m, 1.1025m, 0.48m, 1_126_950m, 1_121_550m, 0.30m, true, 0.14794521m)
        ],
        5,
        [
            new PricingErrorReportLine(1, true, CompensationPosition.Disadvantaged, 97.66m, 88.7397m, 97.66m, false, CompensationRemedy.Units),
            new PricingErrorReportLine(2, false, CompensationPosition.Disadvantaged, 14.65m, 13.3110m, 14.65m, false, CompensationRemedy.Payment),
            new PricingErrorReportLine(3, true, CompensationPosition.Advantaged, -27m, null, null, false, null),
            new PricingErrorReportLine(4, true, CompensationPosition.Disadvantaged, 2.39m, 2.1697m, 2.39m, true, null),
            new PricingErrorReportLine(5, false, CompensationPosition.Advantaged, -212m, null, null, false, null)
        ],
        5m,
        239m,
        0.29589042m,
        239.30m,
        "PE-7C1E44B09A3F",
        FirmPaymentStatus.Received,
        At(24, 9),
        PricingErrorOutcome.Material,
        "Both days are above the threshold.",
        new PricingErrorReportDecision("Alex Admin", At(21, 10)),
        new PricingErrorReportDecision("Blair Admin", At(21, 11)),
        At(23, 13),
        new DateOnly(2027, 6, 11),
        "The corporate actions of every holding are checked each morning.");

    private static PerformanceSection Section(PricingErrorReportContent content, int number)
    {
        content.Sections.Count.ShouldBe(8);
        return content.Sections[number - 1];
    }

    private static List<string> Texts(PricingErrorReportContent content, int number) =>
        Section(content, number).Blocks.OfType<PerformanceText>().Select(block => block.Text).ToList();

    private static PerformanceTable Table(PricingErrorReportContent content, int number) =>
        Section(content, number).Blocks.OfType<PerformanceTable>().ShouldHaveSingleItem();

    private static string[] Row(PricingErrorReportContent content, int number, string label) =>
        [.. Table(content, number).Rows.Single(row => row[0] == label).Skip(1)];

    /// <summary>Fund-tax R33: an account whose units moved for tax sent no instruction.</summary>
    [TestCase(1, "1 account had units cancelled for tax, or issued for a tax credit, at these prices.")]
    [TestCase(3, "3 accounts had units cancelled for tax, or issued for a tax credit, at these prices.")]
    public void EntriesForTax_AreCountedApartFromTheInstructions(int entries, string sentence) =>
        Texts(PricingErrorReport.Build(Applied() with { TaxEntryCount = entries }, GeneratedAt), 4).ShouldBe(
        [
            "5 instructions to buy or to redeem units were dealt at these prices.", sentence, "The fund has one class of units."
        ]);

    [Test]
    public void TheExample_IsPrintedInTheOrderOfTheRegulation()
    {
        var content = PricingErrorReport.Build(Applied(), GeneratedAt);

        (content.Title, content.FirmName, content.FooterTitle, content.CheckFailure)
            .ShouldBe(("Pricing Error Report", "Demo Wealth Limited", "Pricing Error Report, North Balanced Fund, 2027-06-08 to 2027-06-09", null));
        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street"]);
        content.Header.ShouldBe([
            "Fund: North Balanced Fund (NBF), NZD", "Supervisor: Example Trustees Limited", "Status: Applied, settled",
            "Generated: 2027-06-25 10:00 (UTC)"]);
        content.Sections.Select(section => section.Title).ShouldBe([
            "1. The fund", "2. The nature and the cause", "3. The size", "4. Who was affected", "5. The dates", "6. What was done, or will be",
            "7. What was done so that it does not happen again", "8. What to know about these figures"]);
        Texts(content, 1).ShouldBe(["North Balanced Fund (NBF), a managed fund of Demo Wealth Limited."]);
        Texts(content, 2).ShouldBe([Cause]);
        Table(content, 3).Columns.ShouldBe([
            "Pricing day", "Published price", "Correct price", "Difference, of the correct price", "Net asset value used", "Correct net asset value",
            "Threshold of the fund", "Reaches the threshold"]);
        Table(content, 3).Rows.ShouldBe(
        [
            ["2027-06-08", "1.1059", "1.1005", "0.49%", "1,107,560.00 NZD", "1,102,160.00 NZD", "0.30%", "Yes"],
            ["2027-06-09", "1.1078", "1.1025", "0.48%", "1,126,950.00 NZD", "1,121,550.00 NZD", "0.30%", "Yes"]
        ]);
        Texts(content, 3).Single().ShouldStartWith("The largest difference is 0.49% of the correct price.");
        Texts(content, 4).ShouldBe(["5 instructions to buy or to redeem units were dealt at these prices.", "The fund has one class of units."]);
        Table(content, 5).Rows.ShouldBe(
        [
            ["First day of the error", "2027-06-08"], ["Last day of the error", "2027-06-09"], ["Found on", "2027-06-21"],
            ["From the first day to the day it was found", "13 days"], ["Cause put right on", "2027-06-11"],
            ["Outcome proposed", "2027-06-21 by Alex Admin: Material. Both days are above the threshold."],
            ["Outcome approved", "2027-06-21 by Blair Admin"]
        ]);
        Texts(content, 6).ShouldBeEmpty();
        Table(content, 6).Rows.ShouldBe(
        [
            ["Owed to those who got too little", "2", "112.31 NZD", ""],
            ["Units issued", "1", "88.7397 units", "On 2027-06-23"],
            ["Money paid into accounts", "1", "14.65 NZD", "On 2027-06-23"],
            ["Money to pay outside the platform", "0", "0.00 NZD", ""],
            ["Below the least compensation, not paid", "1", "2.39 NZD", "The least compensation is 5.00 NZD"],
            ["What the fund lost", "", "239.00 NZD", ""],
            ["Management fee on value that was not there", "", "0.29589042 NZD", ""],
            ["Payment of the firm into the fund", "", "239.30 NZD", "Reference PE-7C1E44B09A3F. Received on 2027-06-24."]
        ]);
        Texts(content, 7).ShouldBe(["The corporate actions of every holding are checked each morning."]);
        Texts(content, 8).ShouldBe([
            "The published prices are not changed. A correct price is worked out from the net asset value that the firm stated for the day.",
            "A difference is measured at the correct price of the day of the deal. No interest is added.",
            "A unit holder who got too much keeps it. The firm pays that amount into the fund.",
            "Dates are UTC dates, and days are calendar days.",
            "Whether an error is material is decided by the firm. The threshold is a setting of the fund."]);
    }

    /// <summary>One Customer with two Accounts is one Customer. Who holds units is asked on the day of the report.</summary>
    [Test]
    public void WhoWasAffected_IsCountedByAccountAndByCustomer()
    {
        var sources = Applied();
        var content = PricingErrorReport.Build(
            sources with { Lines = [.. sources.Lines, sources.Lines[0] with { HoldsUnits = false, Loss = 1m, BelowMinimum = true, Remedy = null }] }, GeneratedAt);

        Table(content, 4).Rows.ShouldBe(
        [
            ["Got too little", "4", "3"], ["Got too little, and hold units of the fund now", "2", "2"],
            ["Got too little, and hold no unit of the fund now", "2", "2"], ["Got too much", "2", "2"],
            ["Got too much, and hold units of the fund now", "1", "1"], ["Got too much, and hold no unit of the fund now", "1", "1"]
        ]);
    }

    private static PricingErrorReportSources Before(PricingErrorStatus status)
    {
        var sources = Applied();
        return sources with
        {
            Status = status, Settled = false, AppliedAt = null, FirmPaymentStatus = FirmPaymentStatus.None, FirmPaymentReceivedAt = null,
            Approved = status == PricingErrorStatus.Proposed ? null : sources.Approved, CorrectedOn = null, PreventionSteps = null, SupervisorName = null,
            Lines = sources.Lines.Select(line => line with { Remedy = null }).ToList()
        };
    }

    [TestCase(PricingErrorStatus.Proposed, "The outcome is proposed and not approved yet.", "Not approved yet.")]
    [TestCase(PricingErrorStatus.Approved, "The compensation is approved and not applied yet.", "2027-06-21 by Blair Admin")]
    public void BeforeItIsApplied_TheReportSaysWhatIsKnown(PricingErrorStatus status, string sentence, string approved)
    {
        var content = PricingErrorReport.Build(Before(status), GeneratedAt);

        content.Header.ShouldContain($"Status: {status}");
        content.Header.ShouldContain("Supervisor: none is recorded for the fund");
        Texts(content, 6).ShouldBe([sentence]);
        Table(content, 6).Rows.Select(row => row[0]).ShouldBe([
            "Owed to those who got too little", "Below the least compensation, not paid", "What the fund lost",
            "Management fee on value that was not there", "Payment of the firm into the fund"]);
        Row(content, 6, "Payment of the firm into the fund").ShouldBe(["", "239.30 NZD", "Reference PE-7C1E44B09A3F. Not received yet."]);
        Row(content, 5, "Outcome approved").ShouldBe([approved]);
        Row(content, 5, "Cause put right on").ShouldBe(["Not stated yet."]);
        Texts(content, 7).ShouldBe(["Not stated yet."]);
    }

    [Test]
    public void AnErrorThatIsNotMaterial_HasItsFigures_AndNothingWasDone()
    {
        var content = PricingErrorReport.Build(
            Before(PricingErrorStatus.NotMaterial) with { Outcome = PricingErrorOutcome.NotMaterial, OutcomeReason = "One deal of 500.00." }, GeneratedAt);

        content.Header.ShouldContain("Status: NotMaterial");
        Texts(content, 6).ShouldBe(["Two people of the firm decided that this error is not material. Nothing was issued or paid."]);
        Row(content, 6, "Owed to those who got too little").ShouldBe(["2", "112.31 NZD", ""]);
        Row(content, 6, "Payment of the firm into the fund").ShouldBe(["", "239.30 NZD", "Not due: the error is not material."]);
        Row(content, 5, "Outcome proposed").ShouldBe(["2027-06-21 by Alex Admin: Not material. One deal of 500.00."]);
    }

    [Test]
    public void AnAppliedErrorThatWaitsForMoney_IsNotSettled_AndOneWithNothingToPaySaysSo()
    {
        var waiting = PricingErrorReport.Build(
            Applied() with { Settled = false, FirmPaymentStatus = FirmPaymentStatus.AwaitingReceipt, FirmPaymentReceivedAt = null }, GeneratedAt);
        waiting.Header.ShouldContain("Status: Applied, not settled");
        Row(waiting, 6, "Payment of the firm into the fund")[^1].ShouldBe("Reference PE-7C1E44B09A3F. Not received yet.");

        var sources = Applied();
        var nothing = PricingErrorReport.Build(
            sources with
            {
                Lines = sources.Lines.Where(line => line.Position == CompensationPosition.Disadvantaged).ToList(), FundLoss = 0m, FirmPaymentAmount = 0m,
                ManagementFeeExcess = 0m, Days = sources.Days.Select(day => day with { ManagementFeeExcess = 0m }).ToList(),
                FirmPaymentStatus = FirmPaymentStatus.None, FirmPaymentReceivedAt = null
            }, GeneratedAt);
        nothing.CheckFailure.ShouldBeNull();
        Row(nothing, 6, "Payment of the firm into the fund").ShouldBe(["", "0.00 NZD", "Nothing to pay."]);
    }

    [Test]
    public void FiguresThatDoNotAddUp_AreAFailureThatNamesThem()
    {
        PricingErrorReport.Build(Applied() with { FundLoss = 238m, FirmPaymentAmount = 238.30m }, GeneratedAt).CheckFailure
            .ShouldBe("The figures of this report do not add up: what the fund lost.");
        PricingErrorReport.Build(Applied() with { ManagementFeeExcess = 0.30m }, GeneratedAt).CheckFailure
            .ShouldBe("The figures of this report do not add up: the management fee on value that was not there.");
        PricingErrorReport.Build(Applied() with { FirmPaymentAmount = 239.29m }, GeneratedAt).CheckFailure
            .ShouldBe("The figures of this report do not add up: the payment of the firm.");
    }

    [Test]
    public void ThePdf_HasTheFirm_TheHeaderAndEverySection()
    {
        var content = PricingErrorReport.Build(Applied(), GeneratedAt);

        using var document = PdfDocument.Open(PricingErrorReportPdf.Render(content));

        var text = string.Join(' ', document.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text));
        foreach (var line in content.FirmBlock.Concat(content.Header).Concat(content.Sections.Select(section => section.Title))
                     .Concat(["88.7397 units", "239.30 NZD", "2027-06-21 by Blair Admin"]))
        {
            text.ShouldContain(line);
        }

        text.ShouldContain("Pricing Error Report, North Balanced Fund, 2027-06-08 to 2027-06-09");
    }
}
