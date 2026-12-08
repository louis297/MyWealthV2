using System.Text.Json;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.CustomerStatement;
using NUnit.Framework;
using Shouldly;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.UnitTests.Reports;

/// <summary>
/// Report-batches R5, R8, R18, R21: the parameters of a batch and of a schedule for every Customer, and the snapshots of a
/// batch, of a run and of one execution. The Customer Statement and the Performance Report share them.
/// </summary>
public class ReportBatchParametersTests
{
    private static readonly Guid Customer = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    // The last final day is 2026-12-31.
    private static readonly DateOnly Today = new(2027, 1, 2);

    private static ReportBatchBinding Bind(string json)
    {
        using var document = JsonDocument.Parse(json);
        return ReportBatchParameters.Bind(document.RootElement, Today);
    }

    private static void ShouldRefuse(string json, string key, string message)
    {
        var exception = Should.Throw<ValidationException>(() => Bind(json));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    private static string BindSchedule(string json)
    {
        using var document = JsonDocument.Parse(json);
        return ReportBatchParameters.BindSchedule(document.RootElement);
    }

    private static void ShouldRefuseSchedule(string json, string key, string message)
    {
        var exception = Should.Throw<ValidationException>(() => BindSchedule(json));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    [Test]
    public void TwoDays_AreTheBindingAndTheSnapshotOfTheBatch()
    {
        var binding = Bind("""{"to":"2026-12-31","from":"2026-10-01"}""");

        (binding.From, binding.To).ShouldBe((new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 31)));
        binding.SnapshotJson.ShouldBe("""{"from":"2026-10-01","to":"2026-12-31"}""");
    }

    [Test]
    public void BothDays_AreRequired()
    {
        ShouldRefuse("""{"to":"2026-12-31"}""", "from", "from is required.");
        ShouldRefuse("""{"from":null,"to":"2026-12-31"}""", "from", "from is required.");
        ShouldRefuse("""{"from":"2026-10-01"}""", "to", "to is required.");
        ShouldRefuse("{}", "from", "from is required.");
    }

    [Test]
    public void ACustomer_IsRefused() =>
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-10-01","to":"2026-12-31"}""", "customerId", "A batch names no customer.");

    [Test]
    public void APeriod_IsForASchedule() =>
        ShouldRefuse("""{"period":"LastQuarter","from":"2026-10-01","to":"2026-12-31"}""", "period", "period is for a schedule.");

    [Test]
    public void AnyOtherField_IsUnknown() =>
        ShouldRefuse("""{"from":"2026-10-01","to":"2026-12-31","asOf":"2026-12-31"}""", "parameters", "unknown field.");

    [TestCase("""{"from":"2026-02-30","to":"2026-12-31"}""")]
    [TestCase("""{"from":"2026-10-01","to":20261231}""")]
    [TestCase("""{"customerId":42,"from":"2026-10-01","to":"2026-12-31"}""")]
    [TestCase("[]")]
    public void AValueOfTheWrongType_IsNotValid(string json) =>
        ShouldRefuse(json, "parameters", "parameters are not valid.");

    // The checks and the messages of a request by hand (customer-statement R5, performance-report R10).
    [Test]
    public void TheClock_ChecksTheDaysAsARequestDoes()
    {
        Bind("""{"from":"2026-10-01","to":"2026-12-31"}""").To.ShouldBe(new DateOnly(2026, 12, 31));
        ShouldRefuse("""{"from":"2026-10-01","to":"2027-01-01"}""", "to",
            "to must be on or before 2026-12-31, the last day whose prices are final.");
        ShouldRefuse("""{"from":"2027-01-01","to":"2026-12-31"}""", "from",
            "from must be on or before 2026-12-31, the last day whose prices are final.");
        ShouldRefuse("""{"from":"2026-12-01","to":"2026-11-30"}""", "from", "from must be on or before to.");
        Bind("""{"from":"2016-12-24","to":"2026-12-31"}""").From.ShouldBe(new DateOnly(2016, 12, 24));
        ShouldRefuse("""{"from":"2016-12-23","to":"2026-12-31"}""", "from", "A period covers at most 3,660 days.");
    }

    [Test]
    public void TheSnapshotOfABatch_BindsAgain_ToTheSameSnapshot()
    {
        var snapshot = Bind("""{"from":"2026-10-01","to":"2026-12-31"}""").SnapshotJson;

        Bind(snapshot).SnapshotJson.ShouldBe(snapshot);
    }

    // R8: the snapshot a request for that Customer would store.
    [Test]
    public void TheExecutionOfACustomer_IsTheSnapshotOfARequestForThatCustomer()
    {
        var snapshot = ReportBatchParameters.ExecutionSnapshot("""{"from":"2026-10-01","to":"2026-12-31"}""", Customer);

        snapshot.ShouldBe($$"""{"customerId":"{{Customer}}","from":"2026-10-01","to":"2026-12-31"}""");
        using var document = JsonDocument.Parse(snapshot);
        CustomerStatementBinder.Bind(document.RootElement, Today).SnapshotJson.ShouldBe(snapshot);
    }

    [TestCase("LastMonth")]
    [TestCase("LastQuarter")]
    [TestCase("LastHalfYear")]
    [TestCase("LastYear")]
    public void AScheduleForEveryCustomer_TakesAPeriodOnly(string name) =>
        BindSchedule($$"""{"period":"{{name}}"}""").ShouldBe($$"""{"period":"{{name}}"}""");

    [Test]
    public void EachBadScheduleParameter_IsRefusedAtItsField()
    {
        ShouldRefuseSchedule("{}", "period", "period is required.");
        ShouldRefuseSchedule($$"""{"customerId":"{{Customer}}","period":"LastQuarter"}""", "customerId",
            "A schedule for every customer names no customer.");
        ShouldRefuseSchedule("""{"from":"2026-10-01","to":"2026-12-31"}""", "period",
            "A schedule of this report takes period, not from and to.");
        ShouldRefuseSchedule("""{"period":"LastQuarter","to":"2026-12-31"}""", "period",
            "A schedule of this report takes period, not from and to.");
        ShouldRefuseSchedule("""{"period":"quarter"}""", "period",
            "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        ShouldRefuseSchedule("""{"period":"LastQuarter","everyCustomer":true}""", "parameters", "unknown field.");
    }

    // R21: the days of the schedule period before the run day; the run makes no check by the clock.
    [Test]
    public void ARun_IsTheSnapshotOfABatchWithTheTwoDaysOfThePeriod()
    {
        using var document = JsonDocument.Parse("""{"period":"LastQuarter"}""");

        var run = ReportBatchParameters.RunSnapshot(document.RootElement, new DateOnly(2027, 1, 3));
        (run.From, run.To, run.SnapshotJson).ShouldBe((new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 31),
            """{"from":"2026-10-01","to":"2026-12-31"}"""));

        ReportBatchParameters.RunSnapshot(document.RootElement, new DateOnly(2027, 1, 1)).SnapshotJson
            .ShouldBe("""{"from":"2026-10-01","to":"2026-12-31"}""");
    }
}
