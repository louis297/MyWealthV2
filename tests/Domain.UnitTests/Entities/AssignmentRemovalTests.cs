using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Advice-assignments R16: a removed assignment keeps how it ended.</summary>
public class AssignmentRemovalTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);

    private static AccountPortfolioAssignment Active() => AccountPortfolioAssignment.Assign(null, 4, 8, 15, "adviser", At);

    [Test]
    public void AnActiveAssignment_HasNoRemoval()
    {
        ShouldHave(Active(), null, null, null);
    }

    [TestCase(AssignmentRemovalKind.Unassigned)]
    [TestCase(AssignmentRemovalKind.PortfolioDisabled)]
    [TestCase(AssignmentRemovalKind.Replaced)]
    public void ARemoval_KeepsTheTimeTheCallerAndTheKind(AssignmentRemovalKind kind)
    {
        var assignment = Active();

        assignment.Remove(kind, " someone ", At.AddDays(1));

        assignment.Status.ShouldBe(AssignmentStatus.Removed);
        ShouldHave(assignment, kind, "someone", At.AddDays(1));
    }

    [Test]
    public void AnAssignOfAnotherPortfolio_RemovesTheOneBefore_AsReplaced_ByTheSameCallerAtTheSameTime()
    {
        var before = Active();

        AccountPortfolioAssignment.Assign(before, 4, 8, 16, "someone", At.AddDays(2));

        ShouldHave(before, AssignmentRemovalKind.Replaced, "someone", At.AddDays(2));
    }

    [Test]
    public void ASecondRemoval_ChangesNothing()
    {
        var assignment = Active();
        assignment.Remove(AssignmentRemovalKind.Unassigned, "someone", At.AddDays(1));

        assignment.Remove(AssignmentRemovalKind.PortfolioDisabled, "another", At.AddDays(2));

        ShouldHave(assignment, AssignmentRemovalKind.Unassigned, "someone", At.AddDays(1));
    }

    private static void ShouldHave(
        AccountPortfolioAssignment assignment, AssignmentRemovalKind? kind, string? by, DateTimeOffset? at)
    {
        assignment.RemovalKind.ShouldBe(kind);
        assignment.RemovedBy.ShouldBe(by);
        assignment.RemovedAt.ShouldBe(at);
    }
}
