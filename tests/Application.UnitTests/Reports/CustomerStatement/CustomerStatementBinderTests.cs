using System.Text.Json;
using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Domain.Reports;
using NUnit.Framework;
using Shouldly;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerStatement;

/// <summary>Customer-statement R4, R5, R8: the parameters, their form, and the checks by the platform's clock.</summary>
public class CustomerStatementBinderTests
{
    private static readonly Guid Customer = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    // The last final day is 2026-07-06.
    private static readonly DateOnly Today = new(2026, 7, 8);

    private static CustomerStatementBinding Bind(string json, DateOnly? today = null)
    {
        using var document = JsonDocument.Parse(json);
        return CustomerStatementBinder.Bind(document.RootElement, today ?? Today);
    }

    private static void ShouldRefuse(string json, string key, string message, DateOnly? today = null)
    {
        var exception = Should.Throw<ValidationException>(() => Bind(json, today));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    private static CustomerStatementScheduleBinding BindSchedule(string json)
    {
        using var document = JsonDocument.Parse(json);
        return CustomerStatementBinder.BindSchedule(document.RootElement);
    }

    private static void ShouldRefuseSchedule(string json, string key, string message)
    {
        var exception = Should.Throw<ValidationException>(() => BindSchedule(json));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    [Test]
    public void TheCode_IsCustomerStatement() =>
        CustomerStatementBinder.Code.ShouldBe("customer-statement");

    [Test]
    public void TheCustomerAndTwoDates_AreTheBindingAndTheSnapshot_InTheOrderOfR4()
    {
        var binding = Bind($$"""{"to":"2026-06-30","from":"2026-04-01","customerId":"{{Customer}}"}""");

        (binding.CustomerId, binding.From, binding.To).ShouldBe((Customer, new DateOnly(2026, 4, 1), new DateOnly(2026, 6, 30)));
        binding.SnapshotJson.ShouldBe($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-06-30"}""");
    }

    [Test]
    public void EachOfTheThree_IsRequired()
    {
        ShouldRefuse("""{"from":"2026-04-01","to":"2026-06-30"}""", "customerId", "customerId is required.");
        ShouldRefuse($$"""{"customerId":"{{Guid.Empty}}","from":"2026-04-01","to":"2026-06-30"}""", "customerId", "customerId is required.");
        ShouldRefuse($$"""{"customerId":"{{Customer}}","to":"2026-06-30"}""", "from", "from is required.");
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":null,"to":"2026-06-30"}""", "from", "from is required.");
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-04-01"}""", "to", "to is required.");
    }

    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","from":"2026-02-30","to":"2026-06-30"}""")]
    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","from":"01/04/2026","to":"2026-06-30"}""")]
    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","from":"2026-04-01","to":20260630}""")]
    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","from":"2026-04-01","to":"2026-06-30T00:00:00Z"}""")]
    [TestCase("""{"customerId":42,"from":"2026-04-01","to":"2026-06-30"}""")]
    public void AValueThatIsNotADate_OrOfAnotherType_IsNotValid(string json) =>
        ShouldRefuse(json, "parameters", "parameters are not valid.");

    [Test]
    public void AnyOtherField_IsUnknown() =>
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-06-30","asOf":"2026-07-01"}""",
            "parameters", "unknown field.");

    [Test]
    public void APeriodOnARequest_IsRefusedAtPeriod() =>
        ShouldRefuse($$"""{"customerId":"{{Customer}}","period":"LastQuarter","from":"2026-04-01","to":"2026-06-30"}""",
            "period", "period is for a schedule.");

    [Test]
    public void ToAfterTheLastFinalDay_IsRefused()
    {
        Bind($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-07-06"}""").To.ShouldBe(new DateOnly(2026, 7, 6));
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-07-07"}""", "to",
            "to must be on or before 2026-07-06, the last day whose prices are final.");
    }

    [Test]
    public void FromAfterTheLastFinalDay_IsRefused() =>
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-07-07","to":"2026-07-06"}""", "from",
            "from must be on or before 2026-07-06, the last day whose prices are final.");

    [Test]
    public void FromAfterTo_IsRefused()
    {
        Bind($$"""{"customerId":"{{Customer}}","from":"2026-03-31","to":"2026-03-31"}""").From.ShouldBe(new DateOnly(2026, 3, 31));
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-03-31"}""", "from", "from must be on or before to.");
    }

    [Test]
    public void MoreThan3660Days_IsRefused()
    {
        // 2016-06-29 to 2026-07-06 is 3,660 days.
        Bind($$"""{"customerId":"{{Customer}}","from":"2016-06-29","to":"2026-07-06"}""").From.ShouldBe(new DateOnly(2016, 6, 29));
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2016-06-28","to":"2026-07-06"}""", "from", "A period covers at most 3,660 days.");
    }

    [TestCase("LastMonth", SchedulePeriod.LastMonth)]
    [TestCase("LastQuarter", SchedulePeriod.LastQuarter)]
    [TestCase("LastHalfYear", SchedulePeriod.LastHalfYear)]
    [TestCase("LastYear", SchedulePeriod.LastYear)]
    public void ASchedule_TakesTheCustomerAndAPeriod(string name, SchedulePeriod period)
    {
        var binding = BindSchedule($$"""{"period":"{{name}}","customerId":"{{Customer}}"}""");

        (binding.CustomerId, binding.Period).ShouldBe((Customer, period));
        binding.SnapshotJson.ShouldBe($$"""{"customerId":"{{Customer}}","period":"{{name}}"}""");
    }

    [Test]
    public void AScheduleRun_IsTheSnapshotOfARequestWithTheTwoDaysOfThePeriod()
    {
        var binding = BindSchedule($$"""{"customerId":"{{Customer}}","period":"LastQuarter"}""");

        CustomerStatementBinder.RunSnapshot(binding, new DateOnly(2026, 7, 3))
            .ShouldBe($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-06-30"}""");
    }

    [Test]
    public void EachBadScheduleParameter_IsRefusedAtItsField()
    {
        ShouldRefuseSchedule("""{"period":"LastQuarter"}""", "customerId", "customerId is required.");
        ShouldRefuseSchedule($$"""{"customerId":"{{Customer}}"}""", "period", "period is required.");
        ShouldRefuseSchedule($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-06-30"}""", "period",
            "A schedule of this report takes period, not from and to.");
        ShouldRefuseSchedule($$"""{"customerId":"{{Customer}}","period":"LastQuarter","to":"2026-06-30"}""", "period",
            "A schedule of this report takes period, not from and to.");
        ShouldRefuseSchedule($$"""{"customerId":"{{Customer}}","period":"quarter"}""", "period",
            "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        ShouldRefuseSchedule($$"""{"customerId":"{{Customer}}","period":"LastQuarter","includeClosedAccounts":false}""",
            "parameters", "unknown field.");
    }

    [Test]
    public void AStoredSnapshot_BindsAgain_ToTheSameSnapshot()
    {
        var snapshot = Bind($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-06-30"}""").SnapshotJson;

        Bind(snapshot).SnapshotJson.ShouldBe(snapshot);
    }
}
