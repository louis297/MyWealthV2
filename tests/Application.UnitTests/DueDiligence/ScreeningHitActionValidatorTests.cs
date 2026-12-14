using System.Text.Json;
using FluentValidation;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-screening R26 to R30, §8.2: the 400s of the four actions on a hit, each at its field, none
/// with the value sent.</summary>
public class ScreeningHitActionValidatorTests
{
    private const string NoteMessage = "Note is required and must be at most 1000 characters.";
    private const string OptionalNoteMessage = "Note must be 1 to 1000 characters.";
    private const string RowVersion = "AAAAAAAAAAE=";

    private static (string Field, string Message)[] Errors<T>(IValidator<T> validator, T command) =>
        validator.Validate(command).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    [Test]
    public void EachAction_WithANoteAndARowVersion_IsValid()
    {
        new MatchScreeningHitCommandValidator().Validate(new MatchScreeningHitCommand { Note = "Seen.", RowVersion = RowVersion })
            .IsValid.ShouldBeTrue();
        new DismissScreeningHitCommandValidator().Validate(new DismissScreeningHitCommand { Note = "Seen.", RowVersion = RowVersion })
            .IsValid.ShouldBeTrue();
        new ConfirmScreeningHitCommandValidator().Validate(new ConfirmScreeningHitCommand { Note = "Seen.", RowVersion = RowVersion })
            .IsValid.ShouldBeTrue();
        new ReopenScreeningHitCommandValidator().Validate(new ReopenScreeningHitCommand { Note = "Seen.", RowVersion = RowVersion })
            .IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void AMatchADismissalAndAReopening_WithoutANote_AreRefusedAtNote(string? note)
    {
        Errors(new MatchScreeningHitCommandValidator(), new MatchScreeningHitCommand { Note = note, RowVersion = RowVersion })
            .ShouldBe([("Note", NoteMessage)]);
        Errors(new DismissScreeningHitCommandValidator(), new DismissScreeningHitCommand { Note = note, RowVersion = RowVersion })
            .ShouldBe([("Note", NoteMessage)]);
        Errors(new ReopenScreeningHitCommandValidator(), new ReopenScreeningHitCommand { Note = note, RowVersion = RowVersion })
            .ShouldBe([("Note", NoteMessage)]);
    }

    [Test]
    public void ANoteOver1000Characters_IsRefusedAtNote_WithoutTheText()
    {
        var note = "Secret note " + new string('n', 1000);

        var errors = Errors(new MatchScreeningHitCommandValidator(), new MatchScreeningHitCommand { Note = note, RowVersion = RowVersion });

        errors.ShouldBe([("Note", NoteMessage)]);
        errors.ShouldAllBe(error => !error.Message.Contains("Secret"));
        Errors(new ConfirmScreeningHitCommandValidator(), new ConfirmScreeningHitCommand { Note = note, RowVersion = RowVersion })
            .ShouldBe([("Note", OptionalNoteMessage)]);
    }

    [Test]
    public void AConfirmation_TakesNoNote_ButNotABlankOne()
    {
        new ConfirmScreeningHitCommandValidator().Validate(new ConfirmScreeningHitCommand { RowVersion = RowVersion })
            .IsValid.ShouldBeTrue();
        Errors(new ConfirmScreeningHitCommandValidator(), new ConfirmScreeningHitCommand { Note = " ", RowVersion = RowVersion })
            .ShouldBe([("Note", OptionalNoteMessage)]);
    }

    [Test]
    public void NoRowVersion_IsRefusedAtRowVersion()
    {
        Errors(new MatchScreeningHitCommandValidator(), new MatchScreeningHitCommand { Note = "Seen." })
            .ShouldBe([("RowVersion", "RowVersion is required.")]);
        Errors(new ConfirmScreeningHitCommandValidator(), new ConfirmScreeningHitCommand())
            .ShouldBe([("RowVersion", "RowVersion is required.")]);
    }

    [Test]
    public void AFieldOfNoRule_IsRefused()
    {
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<MatchScreeningHitCommand>(
            """{ "note": "Seen.", "rowVersion": "AAAAAAAAAAE=", "status": "Match" }""", JsonSerializerOptions.Web));
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<ConfirmScreeningHitCommand>(
            """{ "rowVersion": "AAAAAAAAAAE=", "by": "someone" }""", JsonSerializerOptions.Web));
    }

    [Test]
    public void TheCommands_PrintTheCustomerAndTheHit_AndNoNote()
    {
        var customer = Guid.NewGuid();
        var hit = Guid.NewGuid();

        var text = new DismissScreeningHitCommand { CustomerId = customer, HitId = hit, Note = "Born 1961.", RowVersion = RowVersion }
            .ToString();

        text.ShouldContain(customer.ToString());
        text.ShouldContain(hit.ToString());
        text.ShouldNotContain("1961");
    }
}
