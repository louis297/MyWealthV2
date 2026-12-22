extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Portfolio-purpose BO-I14, BO-I16: the asset category select and texts.</summary>
public class AssetCategoryChoiceTests
{
    [Test]
    public void Values_AreTheNineInTheOrderOfTheRegulations() => AssetCategoryChoice.Values.ShouldBe(
    [
        "CashAndCashEquivalents", "NewZealandFixedInterest", "InternationalFixedInterest", "AustralasianEquities",
        "InternationalEquities", "ListedProperty", "UnlistedProperty", "Commodities", "Other"
    ]);

    [TestCase("CashAndCashEquivalents", "Cash and cash equivalents")]
    [TestCase("NewZealandFixedInterest", "New Zealand fixed interest")]
    [TestCase("InternationalFixedInterest", "International fixed interest")]
    [TestCase("AustralasianEquities", "Australasian equities")]
    [TestCase("InternationalEquities", "International equities")]
    [TestCase("ListedProperty", "Listed property")]
    [TestCase("UnlistedProperty", "Unlisted property")]
    [TestCase("Commodities", "Commodities")]
    [TestCase("Other", "Other (say what it is in the note)")]
    public void Label_ReadsAsBoI14(string value, string label) => AssetCategoryChoice.Label(value).ShouldBe(label);

    [Test]
    public void ListText_IsTheOneCategory_OrHowMany_OrNotCategorised()
    {
        AssetCategoryChoice.ListText(null).ShouldBe("Not categorised");
        AssetCategoryChoice.ListText([]).ShouldBe("Not categorised");
        AssetCategoryChoice.ListText([new AssetCategoryItem("ListedProperty", 100)]).ShouldBe("Listed property");
        AssetCategoryChoice.ListText([new AssetCategoryItem("ListedProperty", 60), new AssetCategoryItem("Commodities", 40)])
            .ShouldBe("Several (2)");
    }
}
