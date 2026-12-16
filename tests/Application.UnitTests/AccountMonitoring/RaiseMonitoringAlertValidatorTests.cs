using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.AccountMonitoring;

/// <summary>Account-monitoring R15, R40: the body of an alert by hand.</summary>
public class RaiseMonitoringAlertValidatorTests
{
    private static IEnumerable<(string Property, string Message)> Errors(string? note) =>
        new RaiseMonitoringAlertCommandValidator()
            .Validate(new RaiseMonitoringAlertCommand { CustomerId = Guid.NewGuid(), Note = note })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ANoteThatIsMissingOrBlank_IsRefusedAtNote(string? note)
    {
        Errors(note).ShouldBe([("Note", MonitoringAlert.NoteMessage)]);
    }

    [Test]
    public void ANoteOf2001Characters_IsRefusedAtNote_AndTheMessageHoldsNoneOfIt()
    {
        var errors = Errors(new string('q', 2001)).ToList();

        errors.ShouldBe([("Note", MonitoringAlert.NoteMessage)]);
        errors.ShouldAllBe(error => !error.Message.Contains("qqq"));
    }

    [Test]
    public void ANoteOf2000Characters_IsTaken()
    {
        Errors(new string('q', 2000)).ShouldBeEmpty();
    }

    [Test]
    public void TheCommand_PrintsTheIdsOnly()
    {
        var customer = Guid.NewGuid();
        var account = Guid.NewGuid();

        new RaiseMonitoringAlertCommand { CustomerId = customer, AccountId = account, Note = "Sample note" }.ToString()
            .ShouldBe($"RaiseMonitoringAlertCommand {{ CustomerId = {customer}, AccountId = {account} }}");
    }
}
