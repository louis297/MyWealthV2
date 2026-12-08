using MyWealthV2.Domain.Reports;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Reports;

/// <summary>Report-batches R11: the status and the counts of a batch, read from its start and its executions.</summary>
public class ReportBatchStatusTests
{
    [Test]
    public void Counts_CountTheItemsByTheStatusOfTheirExecution_AndAddUp()
    {
        var counts = ReportBatchCounts.Of(["Succeeded", "Failed", "Queued", "Succeeded", "Running", "Succeeded"]);

        counts.ShouldBe(new ReportBatchCounts(Queued: 1, Running: 1, Succeeded: 3, Failed: 1));
        counts.Customers.ShouldBe(6);
    }

    [Test]
    public void Counts_OfNoItem_AreZero()
    {
        ReportBatchCounts.Of([]).ShouldBe(new ReportBatchCounts(0, 0, 0, 0));
    }

    [Test]
    public void Counts_OfAStatusThatIsNone_Throw()
    {
        Should.Throw<ArgumentException>(() => ReportBatchCounts.Of(["Waiting"]));
    }

    // §1.1: the batch at 09:00:02, 09:00:03, 09:00:09 and after the retry.
    [TestCase(false, false, 0, 0, 0, 0, ReportBatchStatus.Queued)]
    [TestCase(true, false, 4, 0, 0, 0, ReportBatchStatus.Running)]
    [TestCase(true, false, 0, 1, 3, 0, ReportBatchStatus.Running)]
    [TestCase(true, false, 1, 0, 2, 1, ReportBatchStatus.Running)]
    [TestCase(true, false, 0, 0, 3, 1, ReportBatchStatus.CompletedWithFailures)]
    [TestCase(true, false, 0, 0, 0, 4, ReportBatchStatus.CompletedWithFailures)]
    [TestCase(true, false, 0, 0, 4, 0, ReportBatchStatus.Completed)]
    public void Status_FromTheStartAndTheCounts(
        bool started, bool startFailed, int queued, int running, int succeeded, int failed, ReportBatchStatus expected)
    {
        ReportBatchStatuses.Of(started, startFailed, new ReportBatchCounts(queued, running, succeeded, failed)).ShouldBe(expected);
    }

    [Test]
    public void Status_OfABatchWithNoItem_IsCompleted()
    {
        ReportBatchStatuses.Of(started: true, startFailed: false, new ReportBatchCounts(0, 0, 0, 0)).ShouldBe(ReportBatchStatus.Completed);
    }

    // R12: a batch that has not started and whose start failed.
    [Test]
    public void Status_OfAStartThatFailed_IsFailed()
    {
        ReportBatchStatuses.Of(started: false, startFailed: true, new ReportBatchCounts(0, 0, 0, 0)).ShouldBe(ReportBatchStatus.Failed);
    }
}
