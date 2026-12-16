using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AccountMonitoring;

/// <summary>Account-monitoring R25, R26: a suspicion record, opened and decided once.</summary>
public class SuspicionRecordTests
{
    private static readonly DateTimeOffset At = new(2027, 3, 5, 3, 20, 0, TimeSpan.Zero);
    private static readonly DateOnly Latest = new(2027, 3, 9);
    private static readonly DateOnly FormedOn = new(2027, 3, 5);
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");

    private static SuspicionRecord Open(IReadOnlyCollection<int>? alerts = null) =>
        SuspicionRecord.Open(1, 2, FormedOn, "  Deposit of 150,000 NZD and a withdrawal two days later.  ", alerts ?? [11, 12], Taylor, At, Latest);

    private static void ShouldRefuse(Action act, string field) =>
        Should.Throw<SuspicionRecordRefusal>(act).Field.ShouldBe(field);

    [Test]
    public void ARecord_KeepsTheDayTheTrimmedGroundsTheAlertsAndWhoOpenedIt_AndIsOpen()
    {
        var record = Open();

        record.FormedOn.ShouldBe(FormedOn);
        record.Grounds.ShouldBe("Deposit of 150,000 NZD and a withdrawal two days later.");
        record.Alerts.Select(row => row.AlertId).ShouldBe([11, 12]);
        record.OpenedByUserId.ShouldBe(8);
        record.OpenedByName.ShouldBe("Taylor Admin");
        record.OpenedAt.ShouldBe(At);
        record.Status.ShouldBe(SuspicionStatus.Open);
        record.DecidedAt.ShouldBeNull();
    }

    [Test]
    public void ARecord_NeedsNoAlert()
    {
        Open([]).Alerts.ShouldBeEmpty();
    }

    [Test]
    public void ARecordWithoutGrounds_OrWithMoreThan4000Characters_IsRefused()
    {
        ShouldRefuse(() => SuspicionRecord.Open(1, 2, FormedOn, " ", [], Taylor, At, Latest), "Grounds");
        ShouldRefuse(() => SuspicionRecord.Open(1, 2, FormedOn, new string('x', 4001), [], Taylor, At, Latest), "Grounds");
        SuspicionRecord.Open(1, 2, FormedOn, new string('x', 4000), [], Taylor, At, Latest).Grounds.Length.ShouldBe(4000);
    }

    [Test]
    public void ADayBefore1900_OrAfterTheLatestDay_IsRefused()
    {
        ShouldRefuse(() => SuspicionRecord.Open(1, 2, new DateOnly(1899, 12, 31), "G", [], Taylor, At, Latest), "FormedOn");
        ShouldRefuse(() => SuspicionRecord.Open(1, 2, Latest.AddDays(1), "G", [], Taylor, At, Latest), "FormedOn");
        SuspicionRecord.Open(1, 2, Latest, "G", [], Taylor, At, Latest).FormedOn.ShouldBe(Latest);
    }

    [Test]
    public void ARepeatedAlert_Or51Alerts_AreRefused()
    {
        ShouldRefuse(() => Open([11, 11]), "Alerts");
        ShouldRefuse(() => Open(Enumerable.Range(1, 51).ToList()), "Alerts");
    }

    [Test]
    public void Reported_KeepsTheDayTheReferenceAndWhoDecided()
    {
        var record = Open();

        record.Decide(SuspicionStatus.Reported, new DateOnly(2027, 3, 8), " SAMPLE-2027-0001 ", null, Taylor, At.AddDays(3), Latest);

        record.Status.ShouldBe(SuspicionStatus.Reported);
        record.ReportedOn.ShouldBe(new DateOnly(2027, 3, 8));
        record.Reference.ShouldBe("SAMPLE-2027-0001");
        record.DecisionNote.ShouldBeNull();
        record.DecidedByName.ShouldBe("Taylor Admin");
        record.DecidedAt.ShouldBe(At.AddDays(3));
    }

    [Test]
    public void Reported_OnTheDayOfTheSuspicion_IsTaken_AndADayBeforeIt_OrNone_OrAfterTheLatest_IsRefused()
    {
        Open().Decide(SuspicionStatus.Reported, FormedOn, "R", null, Taylor, At, Latest);
        ShouldRefuse(() => Open().Decide(SuspicionStatus.Reported, FormedOn.AddDays(-1), "R", null, Taylor, At, Latest), "ReportedOn");
        ShouldRefuse(() => Open().Decide(SuspicionStatus.Reported, null, "R", null, Taylor, At, Latest), "ReportedOn");
        ShouldRefuse(() => Open().Decide(SuspicionStatus.Reported, Latest.AddDays(1), "R", null, Taylor, At, Latest), "ReportedOn");
    }

    [Test]
    public void Reported_WithoutAReference_OrWithMoreThan100Characters_IsRefused()
    {
        ShouldRefuse(() => Open().Decide(SuspicionStatus.Reported, FormedOn, null, null, Taylor, At, Latest), "Reference");
        ShouldRefuse(() => Open().Decide(SuspicionStatus.Reported, FormedOn, new string('R', 101), null, Taylor, At, Latest), "Reference");
    }

    [Test]
    public void NotReported_KeepsTheNote_AndNeedsOne_AndTakesNoDayAndNoReference()
    {
        var record = Open();
        record.Decide(SuspicionStatus.NotReported, null, null, " No reasonable grounds after the documents arrived. ", Taylor, At, Latest);
        record.Status.ShouldBe(SuspicionStatus.NotReported);
        record.DecisionNote.ShouldBe("No reasonable grounds after the documents arrived.");
        record.ReportedOn.ShouldBeNull();
        record.Reference.ShouldBeNull();

        ShouldRefuse(() => Open().Decide(SuspicionStatus.NotReported, null, null, null, Taylor, At, Latest), "Note");
        ShouldRefuse(() => Open().Decide(SuspicionStatus.NotReported, FormedOn, null, "Note.", Taylor, At, Latest), "ReportedOn");
        ShouldRefuse(() => Open().Decide(SuspicionStatus.NotReported, null, "R", "Note.", Taylor, At, Latest), "Reference");
    }

    [Test]
    public void ADecidedRecord_IsNotDecidedAgain()
    {
        var record = Open();
        record.Decide(SuspicionStatus.NotReported, null, null, "Note.", Taylor, At, Latest);

        var refusal = Should.Throw<SuspicionRecordRefusal>(() =>
            record.Decide(SuspicionStatus.Reported, FormedOn, "R", null, Taylor, At, Latest));

        refusal.Field.ShouldBe("Status");
        refusal.Message.ShouldBe("The suspicion record is NotReported and cannot be decided.");
        record.Status.ShouldBe(SuspicionStatus.NotReported);
    }
}
