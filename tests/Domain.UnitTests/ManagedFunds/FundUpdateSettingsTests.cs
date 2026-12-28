using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R4 to R6 (docs/features/fund-update.md): the shape of the settings, what a write keeps, and the time of a person in
/// a position.</summary>
public class FundUpdateSettingsTests
{
    private static readonly DateOnly Today = new(2028, 3, 20);
    private static readonly DateTimeOffset Now = new(2028, 3, 20, 1, 0, 0, TimeSpan.Zero);

    private static readonly KeyPersonTerms Rua = new(
        "Rua Example", "Chief investment officer", new DateOnly(2026, 10, 1),
        new OtherPositionTerms("Portfolio manager", "Sample Asset Management Limited", 52, false));

    private static readonly KeyPersonTerms Kit = new("Kit Example", "Senior investment analyst", new DateOnly(2027, 2, 1));

    /// <summary>The settings of §8.1.</summary>
    private static readonly FundUpdateTerms Example = new(
        "Demo Wealth Investment Funds", "The North Balanced Fund invests in a mix of shares, listed property and cash.",
        "https://demowealth.example.test/risk-profile", "https://disclose-register.example.test/offers/NBF", null, null, [Rua, Kit]);

    private static FundUpdateSettings First(FundUpdateTerms terms) => FundUpdateSettings.First(Fund(), terms, 41, "Alex Admin", Today, Now);

    [Test]
    public void TheFirstWrite_KeepsEachField_WhoWroteItAndWhen()
    {
        var settings = First(Example with
        {
            SchemeName = " Demo Wealth Investment Funds ", CurrencyHedging = " None ", Notes = " A note ",
            StatedRiskCategory = new StatedRiskTerms(5, " An index "), PreparedUnderActStated = true
        });

        (settings.TenantId, settings.ManagedFundId).ShouldBe((TenantId, FundId));
        (settings.SchemeName, settings.Description, settings.RiskProfileUrl, settings.OfferRegisterUrl)
            .ShouldBe((Example.SchemeName, Example.Description, Example.RiskProfileUrl, Example.OfferRegisterUrl));
        (settings.CurrencyHedging, settings.Notes, settings.StatedRiskCategory, settings.StatedRiskBasis, settings.PreparedUnderActStated)
            .ShouldBe(("None", "A note", 5, "An index", true));
        (settings.UpdatedByUserId, settings.UpdatedByName, settings.UpdatedAt).ShouldBe((41, "Alex Admin", Now));
        settings.KeyPersonnel.Select(row => (row.TenantId, row.Position, row.Name, row.Title, row.PositionSince)).ShouldBe(
        [
            (TenantId, 1, "Rua Example", "Chief investment officer", new DateOnly(2026, 10, 1)),
            (TenantId, 2, "Kit Example", "Senior investment analyst", new DateOnly(2027, 2, 1))
        ]);
        settings.KeyPersonnel.Select(row => (row.OtherTitle, row.OtherOrganisation, row.OtherMonths, row.OtherIsCurrent)).ShouldBe(
            [("Portfolio manager", "Sample Asset Management Limited", 52, false), (null, null, null, null)]);
    }

    /// <summary>R5: the body is the whole record, so what is left out is gone. A place in the list keeps its row.</summary>
    [Test]
    public void ASecondWrite_ReplacesEveryField()
    {
        var settings = First(Example with { StatedRiskCategory = new StatedRiskTerms(5, "An index"), PreparedUnderActStated = true });
        var firstRow = settings.KeyPersonnel[0];

        settings.Write(new FundUpdateTerms(KeyPersonnel: [Kit]), 42, "Blair Admin", Today, Now.AddDays(1));

        (settings.SchemeName, settings.Description, settings.RiskProfileUrl, settings.OfferRegisterUrl).ShouldBe((null, null, null, null));
        (settings.StatedRiskCategory, settings.StatedRiskBasis, settings.PreparedUnderActStated).ShouldBe((null, null, false));
        (settings.UpdatedByUserId, settings.UpdatedByName, settings.UpdatedAt).ShouldBe((42, "Blair Admin", Now.AddDays(1)));
        settings.KeyPersonnel.ShouldHaveSingleItem().ShouldBeSameAs(firstRow);
        (firstRow.Name, firstRow.OtherTitle, firstRow.OtherMonths).ShouldBe(("Kit Example", null, null));
        settings.Write(new FundUpdateTerms(), 42, "Blair Admin", Today, Now);
        settings.KeyPersonnel.ShouldBeEmpty();
    }

    private static IEnumerable<TestCaseData> OutsideTheShape()
    {
        static TestCaseData Case(FundUpdateTerms terms, string field, string message) => new TestCaseData(terms, field, message).SetArgDisplayNames(field, message);
        static FundUpdateTerms With(KeyPersonTerms person) => new(KeyPersonnel: [Kit, person]);
        const string Https = "must be an https address of at most 300 characters.";

        yield return Case(new(SchemeName: " "), "SchemeName", "SchemeName must be 1 to 200 characters.");
        yield return Case(new(SchemeName: new string('a', 201)), "SchemeName", "SchemeName must be 1 to 200 characters.");
        yield return Case(new(Description: new string('a', 1_001)), "Description", "Description must be 1 to 1,000 characters.");
        yield return Case(new(CurrencyHedging: new string('a', 501)), "CurrencyHedging", "CurrencyHedging must be 1 to 500 characters.");
        yield return Case(new(Notes: new string('a', 2_001)), "Notes", "Notes must be 1 to 2,000 characters.");
        yield return Case(new(RiskProfileUrl: "http://a.example.test"), "RiskProfileUrl", $"RiskProfileUrl {Https}");
        yield return Case(new(RiskProfileUrl: "/risk-profile"), "RiskProfileUrl", $"RiskProfileUrl {Https}");
        yield return Case(new(OfferRegisterUrl: ""), "OfferRegisterUrl", $"OfferRegisterUrl {Https}");
        yield return Case(new(OfferRegisterUrl: "https://a.example.test/" + new string('a', 278)), "OfferRegisterUrl", $"OfferRegisterUrl {Https}");
        yield return Case(new(StatedRiskCategory: new(0, "x")), "StatedRiskCategory.Category", "Category must be a whole number from 1 to 7.");
        yield return Case(new(StatedRiskCategory: new(8, "x")), "StatedRiskCategory.Category", "Category must be a whole number from 1 to 7.");
        yield return Case(new(StatedRiskCategory: new(4.5m, "x")), "StatedRiskCategory.Category", "Category must be a whole number from 1 to 7.");
        yield return Case(new(StatedRiskCategory: new(4, null)), "StatedRiskCategory.Basis", "Basis must be 1 to 1,000 characters.");
        yield return Case(new(KeyPersonnel: [Kit, Kit, Kit, Kit, Kit, Kit]), "KeyPersonnel", "KeyPersonnel lists at most 5 people.");
        yield return Case(With(Kit with { Name = null }), "KeyPersonnel[1].Name", "Name must be 1 to 200 characters.");
        yield return Case(With(Kit with { Position = "" }), "KeyPersonnel[1].Position", "Position must be 1 to 200 characters.");
        yield return Case(With(Kit with { PositionSince = null }), "KeyPersonnel[1].PositionSince", "PositionSince must be a day on or before today (UTC).");
        yield return Case(With(Kit with { PositionSince = Today.AddDays(1) }), "KeyPersonnel[1].PositionSince", "PositionSince must be a day on or before today (UTC).");
        yield return Case(With(Kit with { OtherPosition = new(null, "x", 1, true) }), "KeyPersonnel[1].OtherPosition.Title", "Title must be 1 to 200 characters.");
        yield return Case(With(Kit with { OtherPosition = new("x", " ", 1, true) }), "KeyPersonnel[1].OtherPosition.Organisation", "Organisation must be 1 to 200 characters.");
        yield return Case(With(Kit with { OtherPosition = new("x", "x", 1_201, true) }), "KeyPersonnel[1].OtherPosition.Months", "Months must be a whole number from 0 to 1,200.");
        yield return Case(With(Kit with { OtherPosition = new("x", "x", 1, null) }), "KeyPersonnel[1].OtherPosition.Current", "Current is required: true or false.");
    }

    [TestCaseSource(nameof(OutsideTheShape))]
    public void AFieldOutsideItsShape_IsRefused(FundUpdateTerms terms, string field, string message)
    {
        FundUpdateSettings.Refusals(terms, Today).ShouldBe([new FundUpdateRefusal(field, message)]);
        Should.Throw<DomainException>(() => First(terms)).Message.ShouldBe(message);
    }

    /// <summary>R4: every field at its longest, and none at all.</summary>
    [Test]
    public void TheLimits_AreTaken()
    {
        var url = "https://a.example.test/" + new string('a', 277);
        FundUpdateSettings.Refusals(new FundUpdateTerms(), Today).ShouldBeEmpty();
        FundUpdateSettings.Refusals(
            new FundUpdateTerms(
                new string('a', 200), new string('a', 1_000), url, url, new string('a', 500), new string('a', 2_000),
                [.. Enumerable.Repeat(Kit with { PositionSince = Today, OtherPosition = new("x", "x", 1_200, true) }, 5)],
                new StatedRiskTerms(7, new string('a', 1_000))),
            Today).ShouldBeEmpty();
    }

    /// <summary>R6: 15 days that are left over are a month, and 14 are not.</summary>
    [TestCase("2026-10-01", 18, Description = "17 months and 30 days")]
    [TestCase("2027-02-01", 14)]
    [TestCase("2028-03-17", 0, Description = "14 days")]
    [TestCase("2028-03-16", 1, Description = "15 days")]
    [TestCase("2027-03-17", 12, Description = "A year and 14 days")]
    [TestCase("2027-03-16", 13, Description = "A year and 15 days")]
    [TestCase("2027-03-31", 12)]
    [TestCase("2028-02-29", 1)]
    [TestCase("2028-03-31", 0)]
    [TestCase("2028-04-01", null, Description = "Not in the position yet")]
    public void TheTimeInAPosition_IsInWholeMonths(string since, int? months)
    {
        var settings = FundUpdateSettings.First(
            Fund(), new FundUpdateTerms(KeyPersonnel: [Kit with { PositionSince = DateOnly.Parse(since) }]), 41, "Alex Admin", new DateOnly(2028, 4, 1), Now);

        settings.KeyPersonnel[0].MonthsInPosition(new DateOnly(2028, 3, 31)).ShouldBe(months);
    }
}
