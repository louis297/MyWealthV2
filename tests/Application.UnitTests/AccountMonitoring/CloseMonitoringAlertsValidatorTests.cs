using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.AccountMonitoring;

/// <summary>Account-monitoring R21, R40: the body of a closing.</summary>
public class CloseMonitoringAlertsValidatorTests
{
    private const string AlertsMessage = "Alerts must name open alerts of one customer.";
    private const string OutcomeMessage = "Outcome must be Explained or Unexplained.";

    private static IEnumerable<(string Property, string Message)> Errors(
        IReadOnlyList<Guid>? alerts, string? outcome = "Explained", string? note = "Seen.") =>
        new CloseMonitoringAlertsCommandValidator()
            .Validate(new CloseMonitoringAlertsCommand { Alerts = alerts, Outcome = outcome, Note = note })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage));

    [Test]
    public void OneAndFiftyAlerts_AreTaken()
    {
        Errors([Guid.NewGuid()]).ShouldBeEmpty();
        Errors(Enumerable.Range(0, 50).Select(_ => Guid.NewGuid()).ToList()).ShouldBeEmpty();
    }

    [Test]
    public void NoAlert_FiftyOne_AndARepeat_AreRefusedAtAlerts()
    {
        var one = Guid.NewGuid();
        Errors(null).ShouldBe([("Alerts", AlertsMessage)]);
        Errors([]).ShouldBe([("Alerts", AlertsMessage)]);
        Errors(Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToList()).ShouldBe([("Alerts", AlertsMessage)]);
        Errors([one, one]).ShouldBe([("Alerts", AlertsMessage)]);
    }

    [TestCase(null)]
    [TestCase("explained")]
    [TestCase("Suspicious")]
    public void AnOutcomeThatIsNotExplainedOrUnexplained_IsRefusedAtOutcome(string? outcome)
    {
        Errors([Guid.NewGuid()], outcome).ShouldBe([("Outcome", OutcomeMessage)]);
    }

    [Test]
    public void ANoteThatIsMissingOrTooLong_IsRefusedAtNote_AndTheMessageHoldsNoneOfIt()
    {
        Errors([Guid.NewGuid()], note: null).ShouldBe([("Note", MonitoringAlert.NoteMessage)]);
        var errors = Errors([Guid.NewGuid()], note: new string('q', 2001)).ToList();
        errors.ShouldBe([("Note", MonitoringAlert.NoteMessage)]);
        errors.ShouldAllBe(error => !error.Message.Contains("qqq"));
    }

    [Test]
    public void TheCommand_PrintsTheAlertsAndTheOutcomeOnly()
    {
        var alert = Guid.NewGuid();

        new CloseMonitoringAlertsCommand { Alerts = [alert], Outcome = "Unexplained", Note = "Sample note" }.ToString()
            .ShouldBe($"CloseMonitoringAlertsCommand {{ Alerts = [{alert}], Outcome = Unexplained }}");
    }
}
