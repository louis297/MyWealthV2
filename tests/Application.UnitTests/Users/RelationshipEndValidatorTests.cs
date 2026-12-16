using MyWealthV2.Application.Users.RelationshipEnds;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Users;

/// <summary>Due-diligence-file-and-register R5, R6, R55: the bodies of an end of the business relationship and of its
/// withdrawal.</summary>
public class RelationshipEndValidatorTests
{
    private static readonly DateOnly EndedOn = new(2027, 8, 14);

    private static List<(string Property, string Message)> StateErrors(DateOnly? endedOn, string? note) =>
        new StateRelationshipEndCommandValidator()
            .Validate(new StateRelationshipEndCommand { CustomerId = Guid.NewGuid(), EndedOn = endedOn, Note = note })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToList();

    private static List<(string Property, string Message)> WithdrawErrors(string? note) =>
        new WithdrawRelationshipEndCommandValidator()
            .Validate(new WithdrawRelationshipEndCommand { CustomerId = Guid.NewGuid(), EndId = Guid.NewGuid(), Note = note })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToList();

    [Test]
    public void AnEndWithoutADay_IsRefusedAtEndedOn()
    {
        StateErrors(null, "Closed.").ShouldBe([("EndedOn", BusinessRelationshipEnd.EndedOnMessage)]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AnEndWithoutANote_IsRefusedAtNote(string? note)
    {
        StateErrors(EndedOn, note).ShouldBe([("Note", BusinessRelationshipEnd.NoteMessage)]);
    }

    [Test]
    public void ANoteOf1001_IsRefusedAtNote_AndTheMessageHoldsNoneOfIt()
    {
        var errors = StateErrors(EndedOn, new string('q', 1001));

        errors.ShouldBe([("Note", BusinessRelationshipEnd.NoteMessage)]);
        errors.ShouldAllBe(error => !error.Message.Contains("qqq"));
    }

    [Test]
    public void ANoteOf1000_IsTaken()
    {
        StateErrors(EndedOn, new string('q', 1000)).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void AWithdrawalWithoutANote_IsRefusedAtNote(string? note)
    {
        WithdrawErrors(note).ShouldBe([("Note", BusinessRelationshipEnd.NoteMessage)]);
    }

    [Test]
    public void AWithdrawalNoteOf1001_IsRefused_AndOf1000IsTaken()
    {
        WithdrawErrors(new string('q', 1001)).ShouldBe([("Note", BusinessRelationshipEnd.NoteMessage)]);
        WithdrawErrors(new string('q', 1000)).ShouldBeEmpty();
    }

    [Test]
    public void TheCommands_PrintTheIdsOnly()
    {
        var customer = Guid.NewGuid();
        var end = Guid.NewGuid();

        new StateRelationshipEndCommand { CustomerId = customer, EndedOn = EndedOn, Note = "Sample note" }.ToString()
            .ShouldBe($"StateRelationshipEndCommand {{ CustomerId = {customer} }}");
        new WithdrawRelationshipEndCommand { CustomerId = customer, EndId = end, Note = "Sample note" }.ToString()
            .ShouldBe($"WithdrawRelationshipEndCommand {{ CustomerId = {customer}, EndId = {end} }}");
    }
}
