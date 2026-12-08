using System.Text.Json;
using MyWealthV2.Application.Reports.CustomerTransactions;
using MyWealthV2.Domain.Reports;
using NUnit.Framework;
using Shouldly;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerTransactions;

/// <summary>Report-schedule-period R8–R11: the parameters of the Customer Transactions Report on a request and on a
/// schedule, with a schedule period or two dates.</summary>
public class CustomerTransactionsBinderTests
{
    private static readonly Guid Customer = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    private static CustomerTransactionsBinding Bind(string json)
    {
        using var document = JsonDocument.Parse(json);
        return CustomerTransactionsBinder.Bind(document.RootElement);
    }

    private static CustomerTransactionsScheduleBinding BindSchedule(string json)
    {
        using var document = JsonDocument.Parse(json);
        return CustomerTransactionsBinder.BindSchedule(document.RootElement);
    }

    private static void ShouldRefuse(Action bind, string key, string message)
    {
        var exception = Should.Throw<ValidationException>(bind);
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    [Test]
    public void ARequest_TakesTwoDates_AndItsSnapshotIsUnchanged()
    {
        var binding = Bind($$"""{"customerId":"{{Customer}}","from":"2026-01-01","to":"2026-03-31"}""");

        (binding.CustomerId, binding.From, binding.To, binding.IncludeClosedAccounts)
            .ShouldBe((Customer, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31), false));
        binding.SnapshotJson.ShouldBe(
            $$"""{"customerId":"{{Customer}}","from":"2026-01-01","to":"2026-03-31","includeClosedAccounts":false}""");
    }

    [TestCase("LastMonth")]
    [TestCase("NotAPeriod")]
    public void ARequestWithAPeriod_IsRefusedAtPeriod(string period)
    {
        ShouldRefuse(
            () => Bind($$"""{"customerId":"{{Customer}}","period":"{{period}}","from":"2026-01-01","to":"2026-03-31"}"""),
            "period",
            "period is for a schedule.");
        ShouldRefuse(
            () => Bind($$"""{"customerId":"{{Customer}}","period":"{{period}}"}"""),
            "period",
            "period is for a schedule.");
    }

    [TestCase("LastMonth", SchedulePeriod.LastMonth)]
    [TestCase("LastQuarter", SchedulePeriod.LastQuarter)]
    [TestCase("LastHalfYear", SchedulePeriod.LastHalfYear)]
    [TestCase("LastYear", SchedulePeriod.LastYear)]
    public void AScheduleWithAPeriod_KeepsThePeriod_AndNoDate(string name, SchedulePeriod period)
    {
        var binding = BindSchedule($$"""{"customerId":"{{Customer}}","period":"{{name}}","includeClosedAccounts":true}""");

        (binding.CustomerId, binding.Period, binding.From, binding.To, binding.IncludeClosedAccounts)
            .ShouldBe((Customer, period, null, null, true));
        binding.SnapshotJson.ShouldBe(
            $$"""{"customerId":"{{Customer}}","period":"{{name}}","includeClosedAccounts":true}""");
    }

    [Test]
    public void AScheduleWithAPeriod_DefaultsIncludeClosedAccountsToFalse()
    {
        BindSchedule($$"""{"customerId":"{{Customer}}","period":"LastMonth"}""").SnapshotJson.ShouldBe(
            $$"""{"customerId":"{{Customer}}","period":"LastMonth","includeClosedAccounts":false}""");
    }

    [Test]
    public void AScheduleWithTwoDates_IsBoundAsToday_AndItsSnapshotHasNoPeriod()
    {
        var binding = BindSchedule($$"""{"customerId":"{{Customer}}","from":"2026-01-01","to":"2026-03-31"}""");

        (binding.CustomerId, binding.Period, binding.From, binding.To)
            .ShouldBe((Customer, null, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31)));
        binding.SnapshotJson.ShouldBe(
            $$"""{"customerId":"{{Customer}}","from":"2026-01-01","to":"2026-03-31","includeClosedAccounts":false}""");
    }

    [TestCase(""" "from":"2026-01-01","to":"2026-03-31" """)]
    [TestCase(""" "from":"2026-01-01" """)]
    [TestCase(""" "to":"2026-03-31" """)]
    public void AScheduleWithAPeriodAndADate_IsRefusedAtPeriod(string dates)
    {
        ShouldRefuse(
            () => BindSchedule($$"""{"customerId":"{{Customer}}","period":"LastMonth",{{dates}}}"""),
            "period",
            "Send period, or from and to, not both.");
    }

    [Test]
    public void AScheduleWithNeitherPeriodNorDates_IsRefusedAtFrom_AsToday()
    {
        ShouldRefuse(() => BindSchedule($$"""{"customerId":"{{Customer}}"}"""), "from", "from is required.");
        ShouldRefuse(
            () => BindSchedule($$"""{"customerId":"{{Customer}}","from":"2026-01-01"}"""), "to", "to is required.");
        ShouldRefuse(
            () => BindSchedule($$"""{"customerId":"{{Customer}}","from":"2026-02-01","to":"2026-01-01"}"""),
            "from",
            "from must be on or before to.");
    }

    [TestCase("lastMonth")]
    [TestCase("LastWeek")]
    [TestCase("")]
    [TestCase("1")]
    public void AScheduleWithAnotherName_IsRefusedAtPeriod(string name)
    {
        ShouldRefuse(
            () => BindSchedule($$"""{"customerId":"{{Customer}}","period":"{{name}}"}"""),
            "period",
            "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
    }

    [TestCase("1")]
    [TestCase("true")]
    [TestCase("""{"name":"LastMonth"}""")]
    [TestCase("""["LastMonth"]""")]
    public void APeriodOfAnotherJsonType_IsRefusedAtParameters(string value)
    {
        ShouldRefuse(
            () => BindSchedule($$"""{"customerId":"{{Customer}}","period":{{value}}}"""),
            "parameters",
            "parameters are not valid.");
    }

    [Test]
    public void AScheduleWithNoCustomer_IsRefusedAtCustomerId()
    {
        ShouldRefuse(() => BindSchedule("""{"period":"LastMonth"}"""), "customerId", "customerId is required.");
    }

    [Test]
    public void AScheduleWithAnUnknownField_IsRefusedAtParameters()
    {
        ShouldRefuse(
            () => BindSchedule($$"""{"customerId":"{{Customer}}","period":"LastMonth","date":"2026-01-01"}"""),
            "parameters",
            "unknown field.");
    }
}
