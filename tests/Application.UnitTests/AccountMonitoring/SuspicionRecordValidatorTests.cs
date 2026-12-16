using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.AccountMonitoring;

/// <summary>Account-monitoring R25, R26, R40: the bodies of a suspicion record.</summary>
public class SuspicionRecordValidatorTests
{
    private static IEnumerable<(string Property, string Message)> OpenErrors(
        DateOnly? formedOn = null, string? grounds = "Sample grounds.", IReadOnlyList<Guid>? alerts = null, bool noDay = false) =>
        new OpenSuspicionRecordCommandValidator()
            .Validate(new OpenSuspicionRecordCommand
            {
                CustomerId = Guid.NewGuid(), FormedOn = noDay ? null : formedOn ?? new DateOnly(2027, 3, 5), Grounds = grounds, Alerts = alerts
            })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage));

    [Test]
    public void AWholeBody_IsTaken_WithAlertsOrWithout()
    {
        OpenErrors().ShouldBeEmpty();
        OpenErrors(alerts: [Guid.NewGuid()]).ShouldBeEmpty();
    }

    [Test]
    public void NoDay_NoGrounds_AndARepeatedAlert_AreRefusedAtTheirFields_AndNoMessageHoldsWhatWasSent()
    {
        var one = Guid.NewGuid();
        OpenErrors(noDay: true).ShouldBe([("FormedOn", SuspicionRecord.FormedOnMessage)]);
        OpenErrors(grounds: " ").ShouldBe([("Grounds", SuspicionRecord.GroundsMessage)]);
        var errors = OpenErrors(grounds: new string('q', 4001)).ToList();
        errors.ShouldBe([("Grounds", SuspicionRecord.GroundsMessage)]);
        errors.ShouldAllBe(error => !error.Message.Contains("qqq"));
        OpenErrors(alerts: [one, one]).ShouldBe([("Alerts", SuspicionRecord.AlertsMessage)]);
        OpenErrors(alerts: Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToList()).ShouldBe([("Alerts", SuspicionRecord.AlertsMessage)]);
    }

    [TestCase(null)]
    [TestCase("reported")]
    [TestCase("Open")]
    public void ADecisionThatIsNotReportedOrNotReported_IsRefusedAtDecision(string? decision)
    {
        new DecideSuspicionRecordCommandValidator()
            .Validate(new DecideSuspicionRecordCommand { Decision = decision, RowVersion = "AAAAAAAAB9E=" })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage))
            .ShouldBe([("Decision", SuspicionRecord.DecisionMessage)]);
    }

    [Test]
    public void ADecisionWithoutARowVersion_IsRefusedAtRowVersion()
    {
        new DecideSuspicionRecordCommandValidator()
            .Validate(new DecideSuspicionRecordCommand { Decision = "Reported" })
            .Errors.Select(error => error.PropertyName).ShouldBe(["RowVersion"]);
    }

    [Test]
    public void TheCommands_PrintIdsAndTheDecisionOnly()
    {
        var customer = Guid.NewGuid();
        var alert = Guid.NewGuid();
        var record = Guid.NewGuid();

        new OpenSuspicionRecordCommand { CustomerId = customer, FormedOn = new DateOnly(2027, 3, 5), Grounds = "Sample grounds", Alerts = [alert] }
            .ToString().ShouldBe($"OpenSuspicionRecordCommand {{ CustomerId = {customer}, Alerts = [{alert}] }}");
        new DecideSuspicionRecordCommand { Id = record, Decision = "Reported", Reference = "SAMPLE-0001", Note = "Sample note", RowVersion = "x" }
            .ToString().ShouldBe($"DecideSuspicionRecordCommand {{ Id = {record}, Decision = Reported }}");
    }
}
