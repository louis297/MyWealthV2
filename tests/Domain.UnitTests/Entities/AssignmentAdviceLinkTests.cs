using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Advice-assignments R4, R5, R9: the lines of the advice link of an assignment.</summary>
public class AssignmentAdviceLinkTests
{
    private const string Note = "The customer chose this portfolio and asked for no advice.";

    private static readonly DateTimeOffset At = new(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);

    private static readonly AdvicePerson Alex = new(7, "Alex Adviser");

    private static AccountPortfolioAssignment Assign(AdviceLinkEntry? advice = null) =>
        AccountPortfolioAssignment.Assign(null, 4, 8, 15, "adviser", At, advice: advice);

    [TestCase(31, null)]
    [TestCase(null, Note)]
    [TestCase(31, Note)]
    public void AnAssignThatNamesAdvice_StartsWithALine(int? recommendation, string? note)
    {
        var line = Assign(new AdviceLinkEntry(recommendation, note, Alex)).AdviceLines.ShouldHaveSingleItem();

        line.TenantId.ShouldBe(4);
        line.RecommendationId.ShouldBe(recommendation);
        line.Note.ShouldBe(note);
        line.LinkedByUserId.ShouldBe(7);
        line.LinkedByName.ShouldBe("Alex Adviser");
        line.LinkedAt.ShouldBe(At);
    }

    [Test]
    public void AnAssignThatNamesNone_HasNoLine()
    {
        Assign().AdviceLines.ShouldBeEmpty();
    }

    [Test]
    public void ALaterLine_IsTheAdviceLink_AndChangesNoEarlierOne()
    {
        var assignment = Assign(new AdviceLinkEntry(31, null, Alex));
        assignment.ClearDomainEvents();

        assignment.LinkAdvice(new AdviceLinkEntry(null, Note, new AdvicePerson(9, "Tess Admin")), At.AddDays(3));

        var lines = assignment.AdviceLinesLatestFirst();
        lines.Select(line => (line.RecommendationId, line.Note, line.LinkedByName, line.LinkedAt)).ShouldBe([
            (null, Note, "Tess Admin", At.AddDays(3)),
            (31, null, "Alex Adviser", At)
        ]);
        assignment.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void ARemovedAssignment_TakesNoLine_AndKeepsItsOwn()
    {
        var assignment = Assign(new AdviceLinkEntry(31, null, Alex));
        assignment.Remove(AssignmentRemovalKind.Unassigned, "adviser", At.AddDays(1));

        Should.Throw<DomainException>(() => assignment.LinkAdvice(new AdviceLinkEntry(32, null, Alex), At.AddDays(2)));

        assignment.AdviceLines.ShouldHaveSingleItem().RecommendationId.ShouldBe(31);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ALineWithNeitherPart_IsRefused(string? note)
    {
        Should.Throw<DomainException>(() => Assign(new AdviceLinkEntry(null, note, Alex)))
            .Message.ShouldBe(AssignmentAdviceLink.EmptyMessage);
    }

    [Test]
    public void ANote_IsTrimmed_AndHasAtMost1000Characters()
    {
        var longest = new string('a', 1000);

        Assign(new AdviceLinkEntry(null, $"  {longest} ", Alex)).AdviceLines.ShouldHaveSingleItem().Note.ShouldBe(longest);
        Assign(new AdviceLinkEntry(31, "  ", Alex)).AdviceLines.ShouldHaveSingleItem().Note.ShouldBeNull();
        Should.Throw<DomainException>(() => Assign(new AdviceLinkEntry(31, longest + "a", Alex)))
            .Message.ShouldBe(AssignmentAdviceLink.NoteMessage);
    }

    [TestCase(null, true)]
    [TestCase(1000, true)]
    [TestCase(1001, false)]
    public void IsNote_SaysWhetherTheLengthIsAllowed(int? length, bool allowed)
    {
        AssignmentAdviceLink.IsNote(length is { } count ? $" {new string('a', count)} " : null).ShouldBe(allowed);
    }
}
