using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Reports;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

public class ReportExecutionTests
{
    [Test]
    public void Succeed_SetsTheKey_AndFail_ClearsIt()
    {
        var execution = ReportExecution.Queue(1, 2, "Manual", "{}", 3);
        var key = "11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222.pdf";

        execution.Fail("disk full", ReportFailureKinds.Faulted);
        execution.Status.ShouldBe("Failed");
        execution.ResultStorageKey.ShouldBeNull();
        execution.ErrorMessage.ShouldBe("disk full");

        execution.Succeed(key);
        execution.Status.ShouldBe("Succeeded");
        execution.ResultStorageKey.ShouldBe(key);
        execution.ErrorMessage.ShouldBeNull();

        execution.Fail(new string('x', 2001), ReportFailureKinds.Faulted);
        execution.Status.ShouldBe("Failed");
        execution.ResultStorageKey.ShouldBeNull();
        execution.ErrorMessage.ShouldNotBeNull();
        execution.ErrorMessage!.Length.ShouldBe(2000);
    }

    // Report-batches R15: a Failed execution stores the kind of its failure with its message.
    [TestCase(ReportFailureKinds.Refused)]
    [TestCase(ReportFailureKinds.Faulted)]
    public void Fail_StoresTheKind(string kind)
    {
        var execution = ReportExecution.Queue(1, 2, "Manual", "{}", 3);

        execution.Fail("It failed.", kind);

        (execution.Status, execution.ErrorMessage, execution.FailureKind).ShouldBe(("Failed", "It failed.", kind));
    }

    // R15: an execution that is not Failed has no failure kind.
    [Test]
    public void AnExecutionThatIsNotFailed_HasNoKind()
    {
        var execution = ReportExecution.Queue(1, 2, "Manual", "{}", 3);
        execution.FailureKind.ShouldBeNull();

        execution.MarkRunning();
        execution.FailureKind.ShouldBeNull();

        execution.Fail("It failed.", ReportFailureKinds.Refused);
        execution.Succeed("key.pdf");
        (execution.Status, execution.FailureKind).ShouldBe(("Succeeded", (string?)null));
    }

    [Test]
    public void Fail_WithAKindThatIsNone_Throws()
    {
        var execution = ReportExecution.Queue(1, 2, "Manual", "{}", 3);

        Should.Throw<ArgumentException>(() => execution.Fail("It failed.", "Broken"));
    }
}

/// <summary>Trade-confirmation R7, R8: an execution has an event key if and only if its trigger kind is Event.</summary>
public class ReportExecutionEventKeyTests
{
    [Test]
    public void Queue_WithEventAndAKey_StoresTheKey()
    {
        var execution = ReportExecution.Queue(1, 2, ReportTriggerKinds.Event, "{}", null, eventKey: "fill:Confirmation");

        (execution.TriggerKind, execution.EventKey, execution.TriggeredByUserId).ShouldBe(("Event", "fill:Confirmation", (int?)null));
    }

    [TestCase(ReportTriggerKinds.Manual)]
    [TestCase(ReportTriggerKinds.Scheduled)]
    public void Queue_WithAnotherTriggerKind_HasNoKey(string triggerKind)
    {
        ReportExecution.Queue(1, 2, triggerKind, "{}", 3).EventKey.ShouldBeNull();
        Should.Throw<ArgumentException>(() => ReportExecution.Queue(1, 2, triggerKind, "{}", 3, eventKey: "fill:Confirmation"));
    }

    [TestCase(null)]
    [TestCase("")]
    public void Queue_WithEventAndNoKey_Throws(string? eventKey)
    {
        Should.Throw<ArgumentException>(() => ReportExecution.Queue(1, 2, ReportTriggerKinds.Event, "{}", null, eventKey: eventKey));
    }

    [Test]
    public void Queue_WithAKeyLongerThan100_Throws()
    {
        Should.Throw<ArgumentException>(() => ReportExecution.Queue(1, 2, ReportTriggerKinds.Event, "{}", null, eventKey: new string('k', 101)));
    }

    [Test]
    public void TheTriggerKinds_AreTheThreeOfTheSchema()
    {
        (ReportTriggerKinds.Manual, ReportTriggerKinds.Scheduled, ReportTriggerKinds.Event).ShouldBe(("Manual", "Scheduled", "Event"));
    }
}
