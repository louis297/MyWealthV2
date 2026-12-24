extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>BO16: a 400 from the platform API is shown at its field.</summary>
public class BackOfficeValidationErrorsTests
{
    [Test]
    public void BadRequestWithErrors_GivesTheFirstMessagePerField_IgnoringCase()
    {
        var exception = new PlatformApiException(400, """
            {"title":"One or more validation errors occurred.","status":400,
             "errors":{"Currency":["The tenant already has an active client money account in USD.","second"],
                       "AccountNumber":["This account number is already in use by an active client money account."]}}
            """);

        var errors = ValidationErrors.From(exception);

        errors["currency"].ShouldBe("The tenant already has an active client money account in USD.");
        errors["accountNumber"].ShouldBe("This account number is already in use by an active client money account.");
        errors.Count.ShouldBe(2);
    }

    /// <summary>Back-office-due-diligence BO-D3: the six members of a tenant's due diligence settings.</summary>
    [Test]
    public void BadRequestOfATenant_GivesEachDueDiligenceMember()
    {
        var exception = new PlatformApiException(400, """
            {"status":400,"errors":{"RiskRatings":["r"],"Review":["v"],"Screening":["s"],"IdentityChecks":["i"],"Monitoring":["m"],"RecordKeeping":["k"]}}
            """);

        var errors = ValidationErrors.From(exception);

        errors["RiskRatings"].ShouldBe("r");
        errors["Review"].ShouldBe("v");
        errors["Screening"].ShouldBe("s");
        errors["IdentityChecks"].ShouldBe("i");
        errors["Monitoring"].ShouldBe("m");
        errors["RecordKeeping"].ShouldBe("k");
    }

    /// <summary>Back-office-advice BO-A4: a refused advice setting is shown at its group with the server's sentence, and a
    /// 409 above it.</summary>
    [Test]
    public void RefusedAdviceSettings_GoToTheirGroup_AndAStaleTenantAboveIt()
    {
        var refused = new PlatformApiException(400, """{"status":400,"errors":{"Advice":["AdviceMonths must be a whole number from 1 to 120."]}}""");
        var stale = new PlatformApiException(409, """{"status":409,"code":"stale_row_version"}""");

        DueDiligenceSave.Refusal(refused, AdviceText.SettingsMember)
            .ShouldBe(new SaveRefusal("AdviceMonths must be a whole number from 1 to 120.", null));
        DueDiligenceSave.Refusal(stale, AdviceText.SettingsMember)
            .ShouldBe(new SaveRefusal(null, "This tenant changed. Reload the page."));
    }

    /// <summary>Back-office-disclosure BO-DS8: a refused disclosure setting is shown at the setting with the server's sentence, and
    /// a 409 above the groups.</summary>
    [Test]
    public void RefusedDisclosureSetting_GoesToTheSetting_AndAStaleTenantAboveTheGroups()
    {
        var refused = new PlatformApiException(400, """{"status":400,"errors":{"Disclosure":["AdviceNeedsDisclosure is required."]}}""");
        var stale = new PlatformApiException(409, """{"status":409,"code":"stale_row_version"}""");

        DueDiligenceSave.Refusal(refused, DisclosureText.SettingMember)
            .ShouldBe(new SaveRefusal("AdviceNeedsDisclosure is required.", null));
        DueDiligenceSave.Refusal(stale, DisclosureText.SettingMember)
            .ShouldBe(new SaveRefusal(null, "This tenant changed. Reload the page."));
    }

    [TestCase(400, """{"title":"Tenant is disabled","code":"disabled","target":"tenant"}""")]
    [TestCase(409, """{"title":"Stale","code":"stale_row_version","errors":{"RowVersion":["stale"]}}""")]
    [TestCase(400, "not json")]
    [TestCase(400, "")]
    public void AnythingElse_GivesNoFieldErrors(int status, string body) =>
        ValidationErrors.From(new PlatformApiException(status, body)).ShouldBeEmpty();
}
