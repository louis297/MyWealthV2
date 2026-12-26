extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Where the page of a fund shows a refused new account (docs/backoffice/back-office-managed-funds.md BO-F4, BO-F5).</summary>
public class FundAccountRefusalTests
{
    private static readonly string[] Fields = ["Currency", "AccountNumber"];

    [Test]
    public void AnErrorOfAField_IsAtTheField()
    {
        var refusal = From(400, """{"title":"One or more validation errors occurred.","errors":{"currency":["A second account."],"AccountNumber":["In use."]}}""");

        refusal.AtFields.GetValueOrDefault("Currency").ShouldBe("A second account.");
        refusal.AtFields.GetValueOrDefault("AccountNumber").ShouldBe("In use.");
        refusal.OverForm.ShouldBeNull();
    }

    /// <summary>A write on a Closed fund answers under the empty key (managed-funds §8.2).</summary>
    [Test]
    public void AnErrorUnderTheEmptyKey_IsOverTheForm()
    {
        var refusal = From(400, """{"title":"One or more validation errors occurred.","errors":{"":["A closed managed fund cannot be changed."]}}""");

        refusal.OverForm.ShouldBe("A closed managed fund cannot be changed.");
        refusal.AtFields.ShouldBeEmpty();
    }

    [Test]
    public void AnErrorThatTheFormHasNoFieldFor_IsOverTheForm_BesideThoseAtTheFields()
    {
        var refusal = From(400, """{"errors":{"Currency":["A second account."],"BankFeed":["Not here."]}}""");

        refusal.AtFields.Keys.ShouldBe(["Currency"]);
        refusal.OverForm.ShouldBe("Not here.");
    }

    [Test]
    public void AnyOtherAnswer_IsOverTheFormInWords() =>
        From(409, """{"title":"Tenant is disabled","detail":"Enable the tenant first."}""").OverForm.ShouldBe("Enable the tenant first.");

    private static FundAccountRefusal From(int status, string body) =>
        FundAccountRefusal.From(new PlatformApiException(status, body), Fields);
}
