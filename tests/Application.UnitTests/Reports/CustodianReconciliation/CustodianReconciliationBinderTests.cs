using System.Text.Json;
using MyWealthV2.Application.Reports.CustodianReconciliation;
using NUnit.Framework;
using Shouldly;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.UnitTests.Reports.CustodianReconciliation;

/// <summary>Custodian-reconciliation-report R3: the parameters of a request and the snapshot of an execution.</summary>
public class CustodianReconciliationBinderTests
{
    private const string Account = "1b2c3d4e-0000-4000-8000-00000000000a";
    private const string Run = "5f6a7b8c-0000-4000-8000-00000000000b";

    private static CustodianReconciliationBinding Bind(string json)
    {
        using var document = JsonDocument.Parse(json);
        return CustodianReconciliationBinder.Bind(document.RootElement);
    }

    private static void ShouldRefuse(string json, string key, string message)
    {
        var exception = Should.Throw<ValidationException>(() => Bind(json));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    [Test]
    public void AnAccount_IsTheBindingAndTheSnapshot()
    {
        var binding = Bind($$"""{"safekeepingAccountId":"{{Account}}"}""");

        (binding.SafekeepingAccountId, binding.ReconciliationId).ShouldBe((Guid.Parse(Account), (Guid?)null));
        binding.SnapshotJson.ShouldBe($$"""{"safekeepingAccountId":"{{Account}}"}""");
    }

    [Test]
    public void AnAccountAndARun_AreTheBindingAndTheSnapshot()
    {
        var binding = Bind($$"""{"reconciliationId":"{{Run}}","safekeepingAccountId":"{{Account}}"}""");

        (binding.SafekeepingAccountId, binding.ReconciliationId).ShouldBe((Guid.Parse(Account), (Guid?)Guid.Parse(Run)));
        binding.SnapshotJson.ShouldBe($$"""{"safekeepingAccountId":"{{Account}}","reconciliationId":"{{Run}}"}""");
    }

    [Test]
    public void TheEmptyGuidAsTheRun_IsAsNone()
    {
        var binding = Bind($$"""{"safekeepingAccountId":"{{Account}}","reconciliationId":"{{Guid.Empty}}"}""");

        binding.ReconciliationId.ShouldBeNull();
        binding.SnapshotJson.ShouldBe($$"""{"safekeepingAccountId":"{{Account}}"}""");
    }

    [Test]
    public void TheAccount_IsRequired()
    {
        const string message = "safekeepingAccountId is required.";
        ShouldRefuse("""{}""", "safekeepingAccountId", message);
        ShouldRefuse("""{"safekeepingAccountId":null}""", "safekeepingAccountId", message);
        ShouldRefuse($$"""{"safekeepingAccountId":"{{Guid.Empty}}"}""", "safekeepingAccountId", message);
        ShouldRefuse($$"""{"reconciliationId":"{{Run}}"}""", "safekeepingAccountId", message);
    }

    [Test]
    public void AValueThatIsNotAGuid_AnotherType_OrAnyOtherField_IsRefused()
    {
        const string message = "parameters are not valid.";
        ShouldRefuse("""{"safekeepingAccountId":"SK-1"}""", "parameters", message);
        ShouldRefuse("""{"safekeepingAccountId":12}""", "parameters", message);
        ShouldRefuse($$"""{"safekeepingAccountId":"{{Account}}","reconciliationId":"newest"}""", "parameters", message);
        ShouldRefuse("""[1]""", "parameters", message);
        ShouldRefuse($$"""{"safekeepingAccountId":"{{Account}}","tenantId":"{{Run}}"}""", "parameters", message);
        ShouldRefuse($$"""{"safekeepingAccountId":"{{Account}}","period":"LastMonth"}""", "parameters", message);
        ShouldRefuse($$"""{"safekeepingAccountId":"{{Account}}","asOf":"2026-11-24"}""", "parameters", message);
    }

    [Test]
    public void AStoredSnapshot_BindsAgain()
    {
        var stored = Bind($$"""{"safekeepingAccountId":"{{Account}}","reconciliationId":"{{Run}}"}""");

        Bind(stored.SnapshotJson).ShouldBe(stored);
    }

    private static string BindSchedule(string json)
    {
        using var document = JsonDocument.Parse(json);
        return CustodianReconciliationBinder.BindSchedule(document.RootElement).SnapshotJson;
    }

    /// <summary>R5: a schedule takes the account only, with the checks of a request.</summary>
    [Test]
    public void ASchedule_TakesTheAccount_AndNoRun()
    {
        BindSchedule($$"""{"safekeepingAccountId":"{{Account}}"}""").ShouldBe($$"""{"safekeepingAccountId":"{{Account}}"}""");
        BindSchedule($$"""{"safekeepingAccountId":"{{Account}}","reconciliationId":"{{Guid.Empty}}"}""")
            .ShouldBe($$"""{"safekeepingAccountId":"{{Account}}"}""");

        var named = Should.Throw<ValidationException>(() => BindSchedule($$"""{"safekeepingAccountId":"{{Account}}","reconciliationId":"{{Run}}"}"""));
        named.Errors.Keys.ShouldBe(["reconciliationId"]);
        named.Errors["reconciliationId"].ShouldBe(["A schedule prints the newest run and takes no reconciliationId."]);
        var none = Should.Throw<ValidationException>(() => BindSchedule("""{}"""));
        none.Errors["safekeepingAccountId"].ShouldBe(["safekeepingAccountId is required."]);
        var period = Should.Throw<ValidationException>(() => BindSchedule($$"""{"safekeepingAccountId":"{{Account}}","period":"LastMonth"}"""));
        period.Errors["parameters"].ShouldBe(["parameters are not valid."]);
    }
}
