using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-review R25, §8.2: the 400s of a no-update decision, each at its field, none with the value
/// sent.</summary>
public class DecideNoUpdateValidatorTests
{
    private const string NoteMessage = "Note is required and must be at most 1000 characters.";
    private const string ReasonsMessage = "Reasons must name open review reasons of this record.";

    private static (string Field, string Message)[] Errors(IReadOnlyList<Guid>? reasons, string? note) =>
        new DecideNoUpdateCommandValidator().Validate(new DecideNoUpdateCommand { Reasons = reasons, Note = note })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    [Test]
    public void OneToFiftyReasons_AndANote_AreValid()
    {
        Errors([Guid.NewGuid()], "Nothing changes.").ShouldBeEmpty();
        Errors(Enumerable.Range(0, 50).Select(_ => Guid.NewGuid()).ToList(), new string('a', 1000)).ShouldBeEmpty();
    }

    [Test]
    public void NoReasons_AreRefusedAtReasons()
    {
        Errors(null, "Note.").ShouldBe([("Reasons", ReasonsMessage)]);
        Errors([], "Note.").ShouldBe([("Reasons", ReasonsMessage)]);
    }

    [Test]
    public void FiftyOneReasons_AreRefusedAtReasons()
    {
        Errors(Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToList(), "Note.").ShouldBe([("Reasons", ReasonsMessage)]);
    }

    [Test]
    public void ARepeat_IsRefusedAtReasons()
    {
        var id = Guid.NewGuid();

        Errors([id, id], "Note.").ShouldBe([("Reasons", ReasonsMessage)]);
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void NoNote_IsRefusedAtNote(string? note)
    {
        Errors([Guid.NewGuid()], note).ShouldBe([("Note", NoteMessage)]);
    }

    [Test]
    public void ANoteOf1001_IsRefusedAtNote_WithoutItsText()
    {
        var errors = Errors([Guid.NewGuid()], new string('q', 1001));

        errors.ShouldBe([("Note", NoteMessage)]);
    }

    [Test]
    public void TheCommand_PrintsTheCustomerOnly()
    {
        var customer = Guid.NewGuid();

        new DecideNoUpdateCommand { CustomerId = customer, Reasons = [Guid.NewGuid()], Note = "A secret note." }.ToString()
            .ShouldBe($"DecideNoUpdateCommand {{ CustomerId = {customer} }}");
    }
}
