using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AccountMonitoring;

/// <summary>Account-monitoring R4, R5, R15: an alert of a rule and an alert by hand.</summary>
public class MonitoringAlertTests
{
    private static readonly DateTimeOffset At = new(2027, 1, 11, 2, 15, 3, TimeSpan.Zero);

    private static readonly DueDiligenceActor Adviser = new(7, "Adviser A");

    [TestCase(MonitoringRule.PayerName, AlertSubjectKind.Transaction)]
    [TestCase(MonitoringRule.ExpectedDeposits, AlertSubjectKind.Transaction)]
    [TestCase(MonitoringRule.InAndOut, AlertSubjectKind.Withdrawal)]
    [TestCase(MonitoringRule.NewPayee, AlertSubjectKind.Withdrawal)]
    [TestCase(MonitoringRule.OwnerChange, AlertSubjectKind.InKindTransfer)]
    public void AnAlertOfARule_HasItsSubject_ItsKey_ItsBandAndItsDetail_AndNoPerson(MonitoringRule rule, AlertSubjectKind kind)
    {
        var alert = MonitoringAlert.Raise(1, 2, 3, rule, 44, RiskBand.Medium, """{"a":1}""", At);

        alert.Rule.ShouldBe(rule);
        alert.SubjectKind.ShouldBe(kind);
        alert.SubjectId.ShouldBe(44);
        alert.SubjectTransactionId.ShouldBe(kind == AlertSubjectKind.Transaction ? 44 : null);
        alert.SubjectWithdrawalId.ShouldBe(kind == AlertSubjectKind.Withdrawal ? 44 : null);
        alert.SubjectInKindTransferId.ShouldBe(kind == AlertSubjectKind.InKindTransfer ? 44 : null);
        alert.FactKey.ShouldBe("44");
        alert.Band.ShouldBe(RiskBand.Medium);
        alert.DetailJson.ShouldBe("""{"a":1}""");
        alert.AccountId.ShouldBe(3);
        alert.CustomerId.ShouldBe(2);
        alert.RaisedAt.ShouldBe(At);
        alert.RaisedByUserId.ShouldBeNull();
        alert.Note.ShouldBeNull();
        alert.Status.ShouldBe(MonitoringAlertStatus.Open);
        alert.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void AnAlertOfARule_WithoutADetail_IsRefused()
    {
        Should.Throw<DomainException>(() => MonitoringAlert.Raise(1, 2, 3, MonitoringRule.NewPayee, 44, RiskBand.High, " ", At));
    }

    [Test]
    public void TheRuleOfAPerson_IsNotRaisedByTheCheck()
    {
        Should.Throw<DomainException>(() =>
            MonitoringAlert.Raise(1, 2, 3, MonitoringRule.RaisedByPerson, 44, RiskBand.High, "{}", At));
    }

    [Test]
    public void AnAlertByHand_KeepsThePerson_TheTrimmedNote_AndTheAccount_AndHasNoKeySubjectOrBand()
    {
        var alert = MonitoringAlert.RaiseByPerson(1, 2, 3, Adviser, "  Asked how to pay in cash.  ", At);

        alert.Rule.ShouldBe(MonitoringRule.RaisedByPerson);
        alert.RaisedByUserId.ShouldBe(7);
        alert.RaisedByName.ShouldBe("Adviser A");
        alert.Note.ShouldBe("Asked how to pay in cash.");
        alert.AccountId.ShouldBe(3);
        alert.FactKey.ShouldBeNull();
        alert.SubjectKind.ShouldBeNull();
        alert.SubjectId.ShouldBeNull();
        alert.Band.ShouldBeNull();
        alert.DetailJson.ShouldBeNull();
        alert.Status.ShouldBe(MonitoringAlertStatus.Open);
    }

    [Test]
    public void AnAlertByHand_MayNameNoAccount()
    {
        MonitoringAlert.RaiseByPerson(1, 2, null, Adviser, "A note.", At).AccountId.ShouldBeNull();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AnAlertByHand_WithoutANote_IsRefused(string? note)
    {
        Should.Throw<DomainException>(() => MonitoringAlert.RaiseByPerson(1, 2, null, Adviser, note, At))
            .Message.ShouldBe(MonitoringAlert.NoteMessage);
    }

    [Test]
    public void AnAlertByHand_WithANoteOf2000Characters_IsKept_AndOf2001_IsRefused()
    {
        MonitoringAlert.RaiseByPerson(1, 2, null, Adviser, new string('x', 2000), At).Note!.Length.ShouldBe(2000);
        Should.Throw<DomainException>(() => MonitoringAlert.RaiseByPerson(1, 2, null, Adviser, new string('x', 2001), At));
    }

    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");

    [TestCase(AlertOutcome.Explained)]
    [TestCase(AlertOutcome.Unexplained)]
    public void AClose_KeepsTheOutcome_TheTrimmedNote_ThePersonAndTheTime(AlertOutcome outcome)
    {
        var alert = MonitoringAlert.Raise(1, 2, 3, MonitoringRule.PayerName, 44, RiskBand.Low, "{}", At);

        alert.Close(outcome, "  Payer is the customer's partner.  ", Taylor, At.AddDays(1));

        alert.Status.ShouldBe(MonitoringAlertStatus.Closed);
        alert.Outcome.ShouldBe(outcome);
        alert.ClosingNote.ShouldBe("Payer is the customer's partner.");
        alert.ClosedByUserId.ShouldBe(8);
        alert.ClosedByName.ShouldBe("Taylor Admin");
        alert.ClosedAt.ShouldBe(At.AddDays(1));
        alert.DetailJson.ShouldBe("{}");
    }

    [Test]
    public void AClosedAlert_IsNotClosedAgain()
    {
        var alert = MonitoringAlert.RaiseByPerson(1, 2, null, Adviser, "A note.", At);
        alert.Close(AlertOutcome.Explained, "Seen.", Taylor, At);

        Should.Throw<DomainException>(() => alert.Close(AlertOutcome.Unexplained, "Again.", Taylor, At))
            .Message.ShouldBe(MonitoringAlert.ClosedMessage);
        alert.Outcome.ShouldBe(AlertOutcome.Explained);
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void AClose_WithoutANote_IsRefused_AndTheAlertStaysOpen(string? note)
    {
        var alert = MonitoringAlert.RaiseByPerson(1, 2, null, Adviser, "A note.", At);

        Should.Throw<DomainException>(() => alert.Close(AlertOutcome.Explained, note, Taylor, At))
            .Message.ShouldBe(MonitoringAlert.NoteMessage);
        alert.Status.ShouldBe(MonitoringAlertStatus.Open);
    }
}
