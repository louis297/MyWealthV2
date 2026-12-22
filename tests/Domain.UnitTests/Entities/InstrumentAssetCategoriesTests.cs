using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Instruments;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Portfolio-purpose R4 to R6, R35: <see cref="Instrument.SetAssetCategories"/>.</summary>
public class InstrumentAssetCategoriesTests
{
    private const string RowsMessage =
        "AssetCategories must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";

    private const string NoteRequiredMessage = "AssetCategoryNote is required when a category is Other: say what the asset is.";

    private const string NoteMessage =
        "AssetCategoryNote must be at most 500 characters, and is taken only with at least one category.";

    [Test]
    public void TheNineCategories_AreNumberedInTheOrderOfTheRegulations()
    {
        Enum.GetValues<AssetCategory>().Select(category => ((int)category, category.ToString())).ShouldBe(
        [
            (1, "CashAndCashEquivalents"),
            (2, "NewZealandFixedInterest"),
            (3, "InternationalFixedInterest"),
            (4, "AustralasianEquities"),
            (5, "InternationalEquities"),
            (6, "ListedProperty"),
            (7, "UnlistedProperty"),
            (8, "Commodities"),
            (9, "Other")
        ]);
    }

    [Test]
    public void NewInstrument_IsNotCategorised()
    {
        var instrument = Bal();

        instrument.AssetCategories.ShouldBeEmpty();
        instrument.AssetCategoryNote.ShouldBeNull();
    }

    [Test]
    public void OneRowOf100_IsStoredWithTheInstrumentsTenant()
    {
        var instrument = Bal(tenantId: 7);

        instrument.SetAssetCategories([Row(AssetCategory.AustralasianEquities, 100)], "  A share.  ");

        Rows(instrument).ShouldBe([(AssetCategory.AustralasianEquities, 100)]);
        instrument.AssetCategories.ShouldAllBe(row => row.TenantId == 7);
        instrument.AssetCategoryNote.ShouldBe("A share.");
    }

    [Test]
    public void AFundOverSixCategories_ComesBackInTheOrderOfTheRegulations()
    {
        var instrument = Bal();

        instrument.SetAssetCategories(Split(), null);

        Rows(instrument).ShouldBe(
        [
            (AssetCategory.CashAndCashEquivalents, 5),
            (AssetCategory.NewZealandFixedInterest, 10),
            (AssetCategory.InternationalFixedInterest, 20),
            (AssetCategory.AustralasianEquities, 25),
            (AssetCategory.InternationalEquities, 35),
            (AssetCategory.ListedProperty, 5)
        ]);
    }

    [Test]
    public void ASecondCall_ReplacesTheRowsAndTheNote()
    {
        var instrument = Bal();
        instrument.SetAssetCategories(Split(), "From the fund's target mix.");

        instrument.SetAssetCategories([Row(AssetCategory.Commodities, 60), Row(AssetCategory.CashAndCashEquivalents, 40)], "");

        Rows(instrument).ShouldBe([(AssetCategory.CashAndCashEquivalents, 40), (AssetCategory.Commodities, 60)]);
        instrument.AssetCategoryNote.ShouldBeNull();

        instrument.SetAssetCategories([], null);

        instrument.AssetCategories.ShouldBeEmpty();
    }

    [Test]
    public void NoDomainEvent()
    {
        var instrument = Bal();
        instrument.ClearDomainEvents();

        instrument.SetAssetCategories(Split(), null);

        instrument.AssetCategories.Count.ShouldBe(6);
        instrument.DomainEvents.ShouldBeEmpty();
    }

    private static IEnumerable<TestCaseData> RefusedRows()
    {
        yield return Case("a category twice", Row(AssetCategory.ListedProperty, 50), Row(AssetCategory.ListedProperty, 50));
        yield return Case("a percentage of 0", Row(AssetCategory.ListedProperty, 100), Row(AssetCategory.Commodities, 0));
        yield return Case("a percentage below 0", Row(AssetCategory.ListedProperty, 100), Row(AssetCategory.Commodities, -1));
        yield return Case("a percentage of 101", Row(AssetCategory.ListedProperty, 101));
        yield return Case("percentages with decimals", Row(AssetCategory.ListedProperty, 50.5m), Row(AssetCategory.Commodities, 49.5m));
        yield return Case("a sum of 95", Row(AssetCategory.ListedProperty, 50), Row(AssetCategory.Commodities, 45));
        yield return Case("a sum of 105", Row(AssetCategory.ListedProperty, 50), Row(AssetCategory.Commodities, 55));
        yield return Case("a category that is not one of the nine", Row(0, 100));
        yield return Case("a tenth row",
            [.. Enum.GetValues<AssetCategory>().Select(category => Row(category, 10)), Row(AssetCategory.ListedProperty, 10)]);

        static TestCaseData Case(string name, params AssetCategoryInput[] rows) => new TestCaseData((object)rows).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(RefusedRows))]
    public void RowsThatCannotBeStored_AreRefused(AssetCategoryInput[] rows)
    {
        var instrument = Bal();
        instrument.SetAssetCategories([Row(AssetCategory.Commodities, 100)], "Gold.");

        Instrument.AssetCategoryRefusals(rows, "A note.").ShouldBe([new AssetCategoryRefusal("AssetCategories", RowsMessage)]);
        Should.Throw<DomainException>(() => instrument.SetAssetCategories(rows, "A note.")).Message.ShouldBe(RowsMessage);
        Rows(instrument).ShouldBe([(AssetCategory.Commodities, 100)]);
        instrument.AssetCategoryNote.ShouldBe("Gold.");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void OtherWithNoNote_IsRefused(string? note)
    {
        Instrument.AssetCategoryRefusals([Row(AssetCategory.Commodities, 90), Row(AssetCategory.Other, 10)], note)
            .ShouldBe([new AssetCategoryRefusal("AssetCategoryNote", NoteRequiredMessage)]);
        Instrument.AssetCategoryRefusals([Row(AssetCategory.Other, 100)], "A forestry partnership.").ShouldBeEmpty();
    }

    [Test]
    public void ANoteWithNoRow_IsRefused()
    {
        Instrument.AssetCategoryRefusals([], "A note.").ShouldBe([new AssetCategoryRefusal("AssetCategoryNote", NoteMessage)]);
        Instrument.AssetCategoryRefusals([], "  ").ShouldBeEmpty();
    }

    [Test]
    public void ANoteOf501Characters_IsRefused()
    {
        Instrument.AssetCategoryRefusals([Row(AssetCategory.Other, 100)], new string('n', 501))
            .ShouldBe([new AssetCategoryRefusal("AssetCategoryNote", NoteMessage)]);
        Instrument.AssetCategoryRefusals([Row(AssetCategory.Other, 100)], $" {new string('n', 500)} ").ShouldBeEmpty();
    }

    private static AssetCategoryInput[] Split() =>
    [
        Row(AssetCategory.InternationalEquities, 35),
        Row(AssetCategory.AustralasianEquities, 25),
        Row(AssetCategory.ListedProperty, 5),
        Row(AssetCategory.InternationalFixedInterest, 20),
        Row(AssetCategory.NewZealandFixedInterest, 10),
        Row(AssetCategory.CashAndCashEquivalents, 5)
    ];

    private static AssetCategoryInput Row(AssetCategory category, decimal percent) => new(category, percent);

    private static IEnumerable<(AssetCategory, int)> Rows(Instrument instrument) =>
        instrument.AssetCategories.Select(row => (row.Category, row.Percent));

    private static Instrument Bal(int tenantId = 1) =>
        Instrument.Create(tenantId, "BAL", "Balanced Fund", Currency.Create("NZD", "New Zealand Dollar", 2));
}
