extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The wording of a managed fund (docs/backoffice/back-office-managed-funds.md).</summary>
public class ManagedFundTextTests
{
    private static readonly DateOnly Day = new(2027, 5, 17);

    /// <summary>BO-F2.</summary>
    [Test]
    public void TheDaysOfAUnit_AreTheirDay_OrSayThatNoneIsDoneYet()
    {
        var unit = new ManagedFundUnitItem("NBF", Day, null, Day.AddDays(-1));
        var newUnit = new ManagedFundUnitItem("NBF", null, null, null);

        ManagedFundText.PricedThrough(unit).ShouldBe("2027-05-17");
        ManagedFundText.PricedThrough(newUnit).ShouldBe("Not priced yet");
        ManagedFundText.DealtThrough(unit).ShouldBe("2027-05-16");
        ManagedFundText.DealtThrough(newUnit).ShouldBe("Not dealt yet");
    }
}
