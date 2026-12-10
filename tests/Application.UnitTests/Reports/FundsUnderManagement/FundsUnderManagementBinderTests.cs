using System.Text.Json;
using MyWealthV2.Application.Reports.FundsUnderManagement;
using NUnit.Framework;
using Shouldly;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement;

/// <summary>Funds-under-management-report R24: the parameters of a request and the snapshot of an execution.</summary>
public class FundsUnderManagementBinderTests
{
    // The last final day is 2026-12-31.
    private static readonly DateOnly Today = new(2027, 1, 2);

    private static FundsUnderManagementBinding Bind(string json)
    {
        using var document = JsonDocument.Parse(json);
        return FundsUnderManagementBinder.Bind(document.RootElement, Today);
    }

    private static void ShouldRefuse(string json, string key, string message)
    {
        var exception = Should.Throw<ValidationException>(() => Bind(json));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    [Test]
    public void TwoDays_AreTheBindingAndTheSnapshot()
    {
        var binding = Bind("""{"to":"2026-06-30","from":"2026-04-01"}""");

        (binding.From, binding.To).ShouldBe((new DateOnly(2026, 4, 1), new DateOnly(2026, 6, 30)));
        binding.SnapshotJson.ShouldBe("""{"from":"2026-04-01","to":"2026-06-30"}""");
    }

    [Test]
    public void BothDays_AreRequired()
    {
        ShouldRefuse("""{"to":"2026-12-31"}""", "from", "from is required.");
        ShouldRefuse("""{"from":null,"to":"2026-12-31"}""", "from", "from is required.");
        ShouldRefuse("""{"from":"2026-12-01"}""", "to", "to is required.");
        ShouldRefuse("""{}""", "from", "from is required.");
    }

    [Test]
    public void ADayThatIsNotADate_AnotherType_OrAnUnknownField_IsRefused()
    {
        ShouldRefuse("""{"from":"1 April","to":"2026-06-30"}""", "parameters", "parameters are not valid.");
        ShouldRefuse("""{"from":"2026-04-01","to":20260630}""", "parameters", "parameters are not valid.");
        ShouldRefuse("""[1]""", "parameters", "parameters are not valid.");
        ShouldRefuse("""{"from":"2026-04-01","to":"2026-06-30","customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""", "parameters", "unknown field.");
        ShouldRefuse("""{"from":"2026-04-01","to":"2026-06-30","asOf":"2026-06-30"}""", "parameters", "unknown field.");
    }

    [Test]
    public void APeriod_IsForASchedule() =>
        ShouldRefuse("""{"period":"LastMonth","from":"2026-04-01","to":"2026-06-30"}""", "period", "period is for a schedule.");

    [Test]
    public void TheDays_AreCheckedByTheClock()
    {
        ShouldRefuse("""{"from":"2026-12-01","to":"2027-01-01"}""", "to", "to must be on or before 2026-12-31, the last day whose prices are final.");
        ShouldRefuse("""{"from":"2027-01-01","to":"2027-01-01"}""", "to", "to must be on or before 2026-12-31, the last day whose prices are final.");
        ShouldRefuse("""{"from":"2026-12-31","to":"2026-12-30"}""", "from", "from must be on or before to.");
    }

    [Test]
    public void ThreeHundredSixtySixDays_AreTaken_AndThreeHundredSixtySevenRefused()
    {
        Bind("""{"from":"2024-01-01","to":"2024-12-31"}""").From.ShouldBe(new DateOnly(2024, 1, 1));
        ShouldRefuse("""{"from":"2025-12-30","to":"2026-12-31"}""", "from", "A period covers at most 366 days.");
    }
}

/// <summary>Funds-under-management-report R26: the parameters of a schedule and the snapshot of a run.</summary>
public class FundsUnderManagementScheduleBinderTests
{
    private static string BindSchedule(string json)
    {
        using var document = JsonDocument.Parse(json);
        return FundsUnderManagementBinder.BindSchedule(document.RootElement);
    }

    private static void ShouldRefuse(string json, string key, string message)
    {
        var exception = Should.Throw<ValidationException>(() => BindSchedule(json));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    private static FundsUnderManagementBinding Run(string period, DateOnly runDay)
    {
        using var document = JsonDocument.Parse($$"""{"period":"{{period}}"}""");
        return FundsUnderManagementBinder.RunSnapshot(document.RootElement, runDay);
    }

    [TestCase("LastMonth")]
    [TestCase("LastQuarter")]
    [TestCase("LastHalfYear")]
    [TestCase("LastYear")]
    public void APeriod_IsTheStoredParameters(string period) =>
        BindSchedule($$"""{"period":"{{period}}"}""").ShouldBe($$"""{"period":"{{period}}"}""");

    [Test]
    public void ASchedule_TakesAPeriod_AndNotTwoDays()
    {
        ShouldRefuse("""{}""", "period", "period is required.");
        ShouldRefuse("""{"period":"LastMonth","from":"2026-06-01"}""", "period", "A schedule of this report takes period, not from and to.");
        ShouldRefuse("""{"to":"2026-06-30"}""", "period", "A schedule of this report takes period, not from and to.");
        ShouldRefuse("""{"period":"Monthly"}""", "period", "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        ShouldRefuse("""{"period":"LastMonth","customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""", "parameters", "unknown field.");
    }

    [Test]
    public void ARun_HasTheFirstAndTheLastDayOfItsPeriod_AndALeapYearIsTaken()
    {
        var month = Run("LastMonth", new DateOnly(2026, 7, 3));
        (month.From, month.To).ShouldBe((new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30)));
        month.SnapshotJson.ShouldBe("""{"from":"2026-06-01","to":"2026-06-30"}""");

        var year = Run("LastYear", new DateOnly(2025, 1, 3));
        (year.From, year.To).ShouldBe((new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31)));
        using var snapshot = JsonDocument.Parse(year.SnapshotJson);
        FundsUnderManagementBinder.Bind(snapshot.RootElement, new DateOnly(2025, 1, 3)).To.ShouldBe(new DateOnly(2024, 12, 31));
    }
}
