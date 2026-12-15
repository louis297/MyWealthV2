using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-review R16, §8.2: the note of a reason a person raises, refused at its field without the
/// value sent.</summary>
public class RaiseReviewReasonValidatorTests
{
    private const string NoteMessage = "Note is required and must be at most 1000 characters.";

    private static (string Field, string Message)[] Errors(string? note) =>
        new RaiseReviewReasonCommandValidator().Validate(new RaiseReviewReasonCommand { Note = note })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    [TestCase("The customer sold their business.")]
    [TestCase(" x ")]
    public void ANote_IsValid(string note)
    {
        Errors(note).ShouldBeEmpty();
    }

    [Test]
    public void ANoteOf1000_IsValid()
    {
        Errors(new string('a', 1000)).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void NoNote_IsRefusedAtNote(string? note)
    {
        Errors(note).ShouldBe([("Note", NoteMessage)]);
    }

    [Test]
    public void ANoteOf1001_IsRefusedAtNote_WithoutItsText()
    {
        var note = new string('q', 1001);

        var errors = Errors(note);

        errors.ShouldBe([("Note", NoteMessage)]);
        errors.ShouldAllBe(error => !error.Message.Contains("qqq"));
    }

    [Test]
    public void TheCommand_PrintsTheCustomerOnly()
    {
        var customer = Guid.NewGuid();
        var command = new RaiseReviewReasonCommand { CustomerId = customer, Note = "A secret note." };

        command.ToString().ShouldBe($"RaiseReviewReasonCommand {{ CustomerId = {customer} }}");
    }
}
