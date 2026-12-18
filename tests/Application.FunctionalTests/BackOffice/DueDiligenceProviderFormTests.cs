extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-due-diligence "Screening" and "Identity checks" (BO-D10 to BO-D13): the select of a provider,
/// the country line, the notices and the body of each group.</summary>
public class DueDiligenceProviderFormTests
{
    private static readonly ScreeningConnectionItem Simulator = new("simulator", "Simulator", "NZ", "New Zealand", null);
    private static readonly ScreeningConnectionItem Kosovo = new("kosovo", "Simulator", "XK", null, null);
    private static readonly IdentityCheckConnectionItem Verifier = new("verifier", "Simulator", "AU", "Australia", null);

    private const string WaitsNotice =
        "With no provider, a record is approved only after a person of the firm has recorded a search of their own for every person on it.";

    private const string NoRepeatNotice = "With no provider nobody is screened again.";

    private const string ScreeningNotConfigured =
        "This connection is not configured on this host. No screening is asked of it, and the firm is told that it has no provider. The server takes a save only with a provider of the list or None.";

    private const string IdentityNotConfigured =
        "This connection is not configured on this host. No identity check is asked of it, and the firm is told that it has no provider. The server takes a save only with a provider of the list or None.";

    [Test]
    public void ScreeningSelect_OffersNoneAndTheConnectionsOfTheList_AndChoosesTheItemsConnection()
    {
        var form = ScreeningForm.From(new ScreeningSettingsItem("simulator", true, 30, "NZ", "New Zealand"), [Kosovo, Simulator]);

        form.Provider.Options.ShouldBe([ProviderChoice.None, "kosovo", "simulator"]);
        form.Provider.Options.Select(form.Provider.Label).ShouldBe(["None", "kosovo", "simulator"]);
        form.Provider.Value.ShouldBe("simulator");
        form.Provider.CountryLine.ShouldBe("Holds what it is sent in New Zealand (NZ).");
        form.Provider.NoneConfigured.ShouldBeNull();
        form.ApprovalWaits.ShouldBeTrue();
        form.RepeatDays.ShouldBe(30);
        form.Notices.ShouldBeEmpty();
    }

    [Test]
    public void ScreeningCountryLine_FollowsTheChoice_WithTheCodeAloneWhenTheListHasNoName()
    {
        var form = ScreeningForm.From(new ScreeningSettingsItem("simulator", true, 30), [Kosovo, Simulator]);

        form.Provider.Value = "kosovo";
        form.Provider.CountryLine.ShouldBe("Holds what it is sent in XK.");

        form.Provider.Value = ProviderChoice.None;
        form.Provider.CountryLine.ShouldBeNull();
    }

    /// <summary>BO-D10: the body has the connection or null, approvalWaits, and the days or null.</summary>
    [Test]
    public void ScreeningBody_IsTheConnectionOrNull_TheWaiting_AndTheDaysOrNull()
    {
        var form = ScreeningForm.From(new ScreeningSettingsItem(null, true, 30), [Simulator]);

        form.ToBody().ShouldBe(new ScreeningSettingsInput(null, true, 30));

        form.Provider.Value = "simulator";
        form.ApprovalWaits = false;
        form.RepeatDays = null;
        form.CanSave.ShouldBeTrue();
        form.ToBody().ShouldBe(new ScreeningSettingsInput("simulator", false, null));
    }

    /// <summary>BO-D11: "None" with a waiting approval, and "None" with days, each have their notice.</summary>
    [Test]
    public void ScreeningNotices_FollowTheFieldsAsTheyAre()
    {
        var form = ScreeningForm.From(new ScreeningSettingsItem(null, true, 30), [Simulator]);

        form.Notices.ShouldBe([WaitsNotice, NoRepeatNotice]);

        form.ApprovalWaits = false;
        form.Notices.ShouldBe([NoRepeatNotice]);

        form.RepeatDays = null;
        form.Notices.ShouldBeEmpty();

        form.ApprovalWaits = true;
        form.RepeatDays = 30;
        form.Provider.Value = "simulator";
        form.Notices.ShouldBeEmpty();
    }

    /// <summary>BO-D11: with no connection on the host the select holds "None" and the group says so.</summary>
    [Test]
    public void ScreeningWithNoConnectionOnTheHost_OffersNoneOnly_AndSaysSo()
    {
        var form = ScreeningForm.From(new ScreeningSettingsItem(null, true, 30), []);

        form.Provider.Options.ShouldBe([ProviderChoice.None]);
        form.Provider.NoneConfigured.ShouldBe("No screening connection is configured on this host.");
    }

    /// <summary>BO-D12: a connection of the item that the list does not hold is offered, chosen, and has its notice.</summary>
    [Test]
    public void ScreeningConnectionNotConfigured_IsOfferedLast_ChosenWithItsLabel_AndHasItsNotice()
    {
        var form = ScreeningForm.From(new ScreeningSettingsItem("retired", true, 30), [Simulator]);

        form.Provider.Options.ShouldBe([ProviderChoice.None, "simulator", "retired"]);
        form.Provider.Value.ShouldBe("retired");
        form.Provider.Label("retired").ShouldBe("retired (not configured on this host)");
        form.Provider.CountryLine.ShouldBeNull();
        form.Provider.NotConfiguredNotice.ShouldBe(ScreeningNotConfigured);
        form.Notices.ShouldBe([ScreeningNotConfigured]);

        form.Provider.Value = "simulator";
        form.Provider.NotConfiguredNotice.ShouldBeNull();
        form.Notices.ShouldBeEmpty();
    }

    /// <summary>BO-D13: the identity check select, its country line and its body.</summary>
    [Test]
    public void IdentityChecks_OffersNoneAndTheList_WithTheCountryLine_AndSendsTheNameOrNull()
    {
        var form = IdentityChecksForm.From(new IdentityChecksItem(null), [Verifier]);

        form.Provider.Options.ShouldBe([ProviderChoice.None, "verifier"]);
        form.Provider.Value.ShouldBe(ProviderChoice.None);
        form.ToBody().ShouldBe(new IdentityChecksInput(null));

        form.Provider.Value = "verifier";
        form.Provider.CountryLine.ShouldBe("Holds what it is sent in Australia (AU).");
        form.ToBody().ShouldBe(new IdentityChecksInput("verifier"));
    }

    [Test]
    public void IdentityChecks_ConnectionNotConfigured_OrNoneOnTheHost_SayWhatTheyMean()
    {
        var gone = IdentityChecksForm.From(new IdentityChecksItem("retired"), [Verifier]);
        gone.Provider.Options.ShouldBe([ProviderChoice.None, "verifier", "retired"]);
        gone.Provider.Label("retired").ShouldBe("retired (not configured on this host)");
        gone.Notices.ShouldBe([IdentityNotConfigured]);

        var none = IdentityChecksForm.From(new IdentityChecksItem(null), []);
        none.Provider.NoneConfigured.ShouldBe("No identity check connection is configured on this host.");
    }
}

/// <summary>Back-office-due-diligence S3 to S5 (BO-D2 to BO-D4): the words of a Save, where a refusal goes, and the
/// limits of the numbers.</summary>
public class DueDiligenceSaveTests
{
    [Test]
    public void Saved_And_Changed_AreTheWordsOfTheSpec()
    {
        DueDiligenceSave.Saved.ShouldBe("Saved.");
        DueDiligenceSave.Changed.ShouldBe("This tenant changed. Reload the page.");
    }

    /// <summary>BO-D3: a 400 at the group's member is shown at the group with the server's sentence.</summary>
    [Test]
    public void BadRequestAtTheGroupsMember_IsShownAtTheGroup()
    {
        var exception = new PlatformApiException(400, """
            {"title":"One or more validation errors occurred.","status":400,"errors":{"Screening":["Unknown screening connection."]}}
            """);

        DueDiligenceSave.Refusal(exception, DueDiligenceSave.Screening)
            .ShouldBe(new SaveRefusal("Unknown screening connection.", null));
    }

    /// <summary>BO-D3: a 409 is shown above the groups.</summary>
    [Test]
    public void Conflict_IsShownAboveTheGroups() =>
        DueDiligenceSave.Refusal(new PlatformApiException(409, """{"title":"Stale"}"""), DueDiligenceSave.Review)
            .ShouldBe(new SaveRefusal(null, "This tenant changed. Reload the page."));

    [Test]
    public void AnyOtherFailure_IsShownAboveTheGroups()
    {
        var elsewhere = new PlatformApiException(400, """{"errors":{"Name":["Name must be unique."]}}""");
        DueDiligenceSave.Refusal(elsewhere, DueDiligenceSave.Review).ShouldBe(new SaveRefusal(null, elsewhere.Message));

        var failure = new PlatformApiException(500, "boom");
        DueDiligenceSave.Refusal(failure, DueDiligenceSave.Review).ShouldBe(new SaveRefusal(null, "boom"));
    }

    /// <summary>BO-D4: the limits of each row.</summary>
    [Test]
    public void Limits_AreThoseOfTheRows()
    {
        DueDiligenceLimits.ReviewMonths.ShouldBe(new NumberLimits(1, 120, true));
        DueDiligenceLimits.EnhancedReviewMonths.ShouldBe(new NumberLimits(1, 120, true));
        DueDiligenceLimits.RepeatDays.ShouldBe(new NumberLimits(1, 366, true));
        DueDiligenceLimits.ExpectedDepositsPercent.ShouldBe(new NumberLimits(100, 1000, false));
        DueDiligenceLimits.InAndOutDays.ShouldBe(new NumberLimits(1, 90, false));
        DueDiligenceLimits.NewPayeeDays.ShouldBe(new NumberLimits(1, 90, false));
        DueDiligenceLimits.InAndOutPercent.ShouldBe(new NumberLimits(1, 100, false));
        DueDiligenceLimits.RetentionYears.ShouldBe(new NumberLimits(5, 50, false));
        DueDiligenceLimits.ReviewOverdueDays.ShouldBe(new NumberLimits(1, 365, false));
    }

    /// <summary>BO-D4: a number does not go outside its limits, and only a field that may be empty may be empty.</summary>
    [Test]
    public void Limits_BoundANumber_AndSayWhetherEmptyIsTaken()
    {
        var days = new NumberLimits(1, 366, true);
        days.Clamp(0).ShouldBe(1);
        days.Clamp(400).ShouldBe(366);
        days.Clamp(30).ShouldBe(30);
        days.Clamp(null).ShouldBeNull();
        days.Holds(null).ShouldBeTrue();

        var years = new NumberLimits(5, 50, false);
        years.Clamp(4).ShouldBe(5);
        years.Holds(null).ShouldBeFalse();
        years.Holds(7).ShouldBeTrue();
    }

    [Test]
    public void ScreeningBody_KeepsTheDaysWithinTheirLimits()
    {
        var form = ScreeningForm.From(new ScreeningSettingsItem(null, true, 30), []);
        form.RepeatDays = 500;

        form.ToBody().RepeatDays.ShouldBe(366);
    }
}
