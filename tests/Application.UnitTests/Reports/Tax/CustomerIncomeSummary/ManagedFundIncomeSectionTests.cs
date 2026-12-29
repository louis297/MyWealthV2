using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.Reports.Tax.CustomerIncomeSummary;
using MyWealthV2.Application.TaxYears;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.UnitTests.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.Reports.Tax.CustomerIncomeSummary.IncomeSummaryFixture;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Application.UnitTests.Reports.Tax.CustomerIncomeSummary;

/// <summary>Fund-tax-statements R43 and R44 (docs/features/fund-tax-statements.md): section 8 of the Tax Year Income Summary.</summary>
public class ManagedFundIncomeSectionTests
{
    private const string Sentence = " Section 8 lists income that managed funds of Demo Advisory attributed to you.";
    private const string InNoTotal =
        "This income is not a dividend and not interest. It is in no total of sections 1 to 5. The Fund Tax Statement of the same tax year shows each quarter, the rate and the credits.";
    private const string TwoClocks =
        "The tax year of a managed fund runs from 1 April 2025 to 31 March 2026 by UTC date. The rest of this report cuts the tax year by New Zealand time, so the two differ by the first 13 hours of 1 April.";
    private const string NotFinal =
        "North Balanced Fund: The tax of this fund is not applied through 31 March 2026 yet. Section 8 shows the quarters applied so far.";

    private static UnitHolderTaxSummaryRow Row(int account, string accountName, bool final = true)
    {
        var customer = User.Create(UserRole.Customer, "Cee Customer", "cee@example.test", "id", 7, 31);
        var held = DealingFixtures.AccountOf(account);
        typeof(Account).GetProperty(nameof(Account.Name))!.SetValue(held, accountName);
        FundTaxQuarter[] quarters = final ? [Applied(), AppliedFourthQuarter()] : [Applied()];
        return new UnitHolderTaxSummaryRow(
            UnitHolderTaxSummary.From([.. quarters.SelectMany(quarter => quarter.Lines).Where(line => line.AccountId == account)], final),
            DealingFixtures.Fund(), "NBF", held, customer);
    }

    private static CustomerIncomeSummaryContent Build(CustomerTaxLedgerRead read, params UnitHolderTaxSummaryRow[] rows) =>
        CustomerIncomeSummaryReport.Build(read with { ManagedFundTax = rows }, Names, TaxResidency.NewZealand, GeneratedAt, GeneratedAt);

    [Test]
    public void TheIncomeOfTheFunds_IsASectionOfItsOwn_AndInNoTotal()
    {
        var rows = new[] { Row(B, "B NZD"), Row(C, "C NZD"), Row(D, "D NZD") };
        var without = Build(Read(Example));

        var content = Build(Read(Example), rows);

        content.Sections.Select(section => section.Title).ShouldBe([.. without.Sections.Select(section => section.Title), "8. Income attributed by managed funds"]);
        var table = content.Section(8).Tables().ShouldHaveSingleItem();
        table.Columns.ShouldBe(
        [
            "Fund", "Account", "Reference", "Taxable income or loss", "Of which not taxed by the fund", "Tax paid by the fund for you",
            "Tax credits the fund used", "Rate at the end of the year"
        ]);
        table.Rows.ShouldBe(
        [
            ["North Balanced Fund (NBF)", "B NZD", rows[0].Reference, "2915.38", "0.00", "150.16", "570.08", "28 %"],
            ["North Balanced Fund (NBF)", "C NZD", rows[1].Reference, "1749.58", "0.00", "132.04 credited", "315.75", "10.5 %"],
            ["North Balanced Fund (NBF)", "D NZD", rows[2].Reference, "1166.12", "1166.12", "0.00", "0.00", "0 %"]
        ]);
        content.Section(8).Texts().ShouldBe([InNoTotal, TwoClocks]);
        content.Section(2).Texts()[0].ShouldBe(without.Section(2).Texts()[0] + Sentence);

        // R43: what was there is as it was.
        content.Section(2).Texts().Skip(1).ShouldBe(without.Section(2).Texts().Skip(1));
        foreach (var number in new[] { 1, 3, 4, 5, 6, 7 })
            content.Section(number).Lines().ShouldBe(without.Section(number).Lines());
        content.Complete.ShouldBe(without.Complete);
        content.Header.ShouldBe(without.Header);
    }

    /// <summary>Fund-limits R25: the last quarter of a fund ends on its last PIE day, when that is a day of the tax year.</summary>
    [TestCase("2026-02-10", "10 February 2026")]
    [TestCase("2026-05-10", "31 March 2026")]
    [TestCase(null, "31 March 2026")]
    public void AYearThatIsNotFinal_NamesTheDayItWaitsFor(string? lastPieDay, string named)
    {
        var row = Row(B, "B NZD", final: false) with { LastPieDay = lastPieDay is null ? null : DateOnly.Parse(lastPieDay) };

        Build(Read(Example), row).Section(7).Texts().ShouldContain(NotFinal.Replace("31 March 2026", named));
    }

    [Test]
    public void WithNoSummary_ThereIsNoSection8()
    {
        var content = Build(Read(Example));

        content.Sections.ShouldNotContain(section => section.Title.StartsWith("8."));
        content.Section(2).Texts()[0].ShouldNotContain("Section 8");
    }

    /// <summary>R42, R43: a fund whose year is not final is named with what the figures rest on, and the report stays complete.</summary>
    [Test]
    public void AFundThatIsNotFinal_IsSaidInSection7()
    {
        var content = Build(Read(Example), Row(B, "B NZD", final: false), Row(C, "C NZD", final: false));

        content.Section(7).Texts().Count(text => text == NotFinal).ShouldBe(1);
        content.Section(7).Texts().ShouldContain("What these figures rest on");
        content.Section(8).Texts().ShouldBe([InNoTotal, TwoClocks]);
        content.Complete.ShouldBe(Build(Read(Example)).Complete);
    }

    /// <summary>R43: with no dividend and no interest there is no section 7 to carry the line.</summary>
    [Test]
    public void WithNothingPaid_Section8FollowsSection2_AndCarriesTheLine()
    {
        var nothing = Read(Year([]));

        var content = Build(nothing, Row(B, "B NZD", final: false));

        content.Sections.Select(section => section.Title)
            .ShouldBe(["1. Summary", "2. About this report", "8. Income attributed by managed funds"]);
        content.Section(8).Texts().ShouldBe([InNoTotal, TwoClocks, NotFinal]);
        content.Section(2).Texts()[0].ShouldEndWith(Sentence);
    }

    [Test]
    public void ThePdf_HasTheSection()
    {
        using var document = PdfDocument.Open(CustomerIncomeSummaryPdf.Render(Build(Read(Example), Row(B, "B NZD"))));

        string.Concat(document.GetPages().SelectMany(page => page.Letters).Select(letter => letter.Value)).Replace(" ", "", StringComparison.Ordinal)
            .ShouldContain("8.Incomeattributedbymanagedfunds");
    }
}
