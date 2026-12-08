using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Report-batches R3, R9, R12, R13: a batch, its start and the failure of its start, and its items.</summary>
public class ReportBatchTests
{
    private static readonly DateTimeOffset At = new(2027, 1, 3, 9, 0, 3, TimeSpan.Zero);

    [Test]
    public void Queue_Manual_KeepsTheReportTheParametersAndThePerson_AndHasNotStarted()
    {
        var batch = ReportBatch.Queue(4, 9, "Manual", """{"from":"2026-10-01","to":"2026-12-31"}""", triggeredByUserId: 7);

        batch.PublicId.ShouldNotBe(Guid.Empty);
        (batch.TenantId, batch.ReportId, batch.TriggerKind, batch.TriggeredByUserId, batch.ScheduleId).ShouldBe((4, 9, "Manual", (int?)7, (int?)null));
        batch.ParametersJson.ShouldBe("""{"from":"2026-10-01","to":"2026-12-31"}""");
        (batch.StartedAt, batch.StartFailedAt, batch.StartError).ShouldBe(((DateTimeOffset?)null, (DateTimeOffset?)null, (string?)null));
    }

    [Test]
    public void Queue_Scheduled_KeepsTheSchedule_AndNoPerson()
    {
        var batch = ReportBatch.Queue(4, 9, "Scheduled", "{}", triggeredByUserId: null, scheduleId: 12);

        (batch.TriggerKind, batch.TriggeredByUserId, batch.ScheduleId).ShouldBe(("Scheduled", (int?)null, (int?)12));
    }

    // Invariant: a schedule if and only if Scheduled, a person if and only if Manual.
    [TestCase("Manual", null, null)]
    [TestCase("Manual", 7, 12)]
    [TestCase("Scheduled", null, null)]
    [TestCase("Scheduled", 7, 12)]
    [TestCase("Event", 7, null)]
    public void Queue_WithATriggerThatDoesNotMatch_Throws(string triggerKind, int? person, int? schedule)
    {
        Should.Throw<ArgumentException>(() => ReportBatch.Queue(4, 9, triggerKind, "{}", person, schedule));
    }

    [Test]
    public void MarkStarted_StoresTheTime_AndASecondStartThrows()
    {
        var batch = ReportBatch.Queue(4, 9, "Manual", "{}", 7);

        batch.MarkStarted(At);

        batch.StartedAt.ShouldBe(At);
        Should.Throw<InvalidOperationException>(() => batch.MarkStarted(At.AddMinutes(1)));
    }

    // R12: the message and the time of a start that failed, then cleared by a retry (R13).
    [Test]
    public void FailStart_KeepsTheMessageAndTheTime_AndClearStartFailure_RemovesThem()
    {
        var batch = ReportBatch.Queue(4, 9, "Manual", "{}", 7);

        batch.FailStart("The database was not reachable.", At);
        (batch.StartFailedAt, batch.StartError, batch.StartedAt).ShouldBe(((DateTimeOffset?)At, "The database was not reachable.", (DateTimeOffset?)null));

        batch.ClearStartFailure();
        (batch.StartFailedAt, batch.StartError).ShouldBe(((DateTimeOffset?)null, (string?)null));

        batch.MarkStarted(At.AddMinutes(5));
        batch.StartedAt.ShouldBe(At.AddMinutes(5));
    }

    [Test]
    public void FailStart_OfABatchThatHasStarted_Throws()
    {
        var batch = ReportBatch.Queue(4, 9, "Manual", "{}", 7);
        batch.MarkStarted(At);

        Should.Throw<InvalidOperationException>(() => batch.FailStart("Too late.", At));
    }

    [Test]
    public void FailStart_KeepsAtMost2000Characters()
    {
        var batch = ReportBatch.Queue(4, 9, "Manual", "{}", 7);

        batch.FailStart(new string('x', 2001), At);

        batch.StartError!.Length.ShouldBe(2000);
    }

    [Test]
    public void AnItem_NamesTheExecutionOfItsCustomer_AndARetryNamesTheNewOne()
    {
        var first = ReportExecution.Queue(4, 9, "Scheduled", "{}", null);
        var item = ReportBatchItem.Create(4, 31, 55, first);

        (item.TenantId, item.BatchId, item.CustomerId).ShouldBe((4, 31, 55));
        item.Execution.ShouldBeSameAs(first);

        var second = ReportExecution.Queue(4, 9, "Manual", "{}", 7);
        item.Replace(second);

        item.Execution.ShouldBeSameAs(second);
        (item.BatchId, item.CustomerId).ShouldBe((31, 55));
    }

    // Invariant: an item, its batch, its Customer and its execution are of one Tenant.
    [Test]
    public void AnItem_OfAnExecutionOfAnotherTenant_Throws()
    {
        var execution = ReportExecution.Queue(5, 9, "Scheduled", "{}", null);

        Should.Throw<ArgumentException>(() => ReportBatchItem.Create(4, 31, 55, execution));
        Should.Throw<ArgumentException>(() => ReportBatchItem.Create(4, 31, 55, ReportExecution.Queue(4, 9, "Scheduled", "{}", null)).Replace(execution));
    }
}
