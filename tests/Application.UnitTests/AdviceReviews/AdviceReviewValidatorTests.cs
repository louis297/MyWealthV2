using FluentValidation;
using MyWealthV2.Application.AdviceReviews;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.AdviceReviews;

/// <summary>Advice-review R20, R29, R51: the shape of the two writes that carry a note. No message holds a text that was
/// sent, and neither does the text of a command.</summary>
public class AdviceReviewValidatorTests
{
    private const string Sent = "SECRET";
    private const string ReasonsMessage = "Reasons must name open advice review reasons of this customer.";

    private static string LongNote(int length) => Sent.PadRight(length, 'n');

    [Test]
    public void AReasonByHand_NeedsANoteOf1To1000Characters()
    {
        foreach (var note in new[] { null, "", " \t", LongNote(1001) })
        {
            Errors(new RaiseAdviceReviewReasonCommandValidator(), new RaiseAdviceReviewReasonCommand { Note = note })
                .ShouldBe([("Note", "Note is required and must be at most 1000 characters.")]);
        }

        Errors(new RaiseAdviceReviewReasonCommandValidator(), new RaiseAdviceReviewReasonCommand { Note = LongNote(1000) }).ShouldBeEmpty();
    }

    [Test]
    public void ADecision_NeedsANoteOf1To2000Characters()
    {
        foreach (var note in new[] { null, "", " \t", LongNote(2001) })
        {
            Errors(new DecideNoNewAdviceCommandValidator(), new DecideNoNewAdviceCommand { Reasons = [], Note = note })
                .ShouldBe([("Note", "Note is required and must be at most 2000 characters.")]);
        }

        Errors(new DecideNoNewAdviceCommandValidator(), new DecideNoNewAdviceCommand { Reasons = [], Note = LongNote(2000) }).ShouldBeEmpty();
    }

    [Test]
    public void ADecision_NeedsAListOfUpTo50Reasons_WithoutARepeat()
    {
        var one = Guid.NewGuid();
        foreach (var reasons in new[] { null, [one, one], Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToArray() })
        {
            Errors(new DecideNoNewAdviceCommandValidator(), new DecideNoNewAdviceCommand { Reasons = reasons, Note = Sent })
                .ShouldBe([("Reasons", ReasonsMessage)]);
        }

        foreach (var reasons in new[] { [], [one], Enumerable.Range(0, 50).Select(_ => Guid.NewGuid()).ToArray() })
        {
            Errors(new DecideNoNewAdviceCommandValidator(), new DecideNoNewAdviceCommand { Reasons = reasons, Note = Sent }).ShouldBeEmpty();
        }
    }

    [Test]
    public void TheTextOfACommand_NamesTheCustomer_AndNotTheNote()
    {
        var customer = Guid.NewGuid();
        foreach (var command in new object[]
                 {
                     new RaiseAdviceReviewReasonCommand { CustomerId = customer, Note = Sent },
                     new DecideNoNewAdviceCommand { CustomerId = customer, Reasons = [], Note = Sent }
                 })
        {
            command.ToString()!.ShouldContain(customer.ToString());
            command.ToString()!.ShouldNotContain(Sent);
        }
    }

    private static (string, string)[] Errors<T>(IValidator<T> validator, T command)
    {
        var errors = validator.Validate(command).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();
        errors.ShouldAllBe(error => !error.ErrorMessage.Contains(Sent));
        return errors;
    }
}
