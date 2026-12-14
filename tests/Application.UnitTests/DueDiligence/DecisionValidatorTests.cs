using FluentValidation;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-decision R10, R13, R15, R16, R18, R19, R46: the 400s of §8.2 for the actions on a record, each
/// at its field, none with the value sent.</summary>
public class DecisionValidatorTests
{
    private const string Secret = "A text that must not appear in a message";

    private static ApproveDueDiligenceCommand Approve(
        string? level = "Standard",
        string? rating = "Low",
        string? reason = "Reason.",
        string? note = null,
        string? rowVersion = "AAAAAAAAAAE=") => new()
    {
        Level = level,
        RiskRating = rating,
        RiskRatingReason = reason,
        Note = note,
        RowVersion = rowVersion
    };

    [Test]
    public void AnApproval_IsValid_WithAndWithoutANote()
    {
        new ApproveDueDiligenceCommandValidator().Validate(Approve()).IsValid.ShouldBeTrue();
        new ApproveDueDiligenceCommandValidator().Validate(Approve(note: "Seen.")).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("Simplified")]
    [TestCase("Unknown")]
    [TestCase("enhanced")]
    [TestCase(" Standard")]
    public void ALevelThatIsNotStandardOrEnhanced_IsRefusedAtLevel(string? level)
    {
        ShouldFailAt(new ApproveDueDiligenceCommandValidator(), Approve(level: level), "Level", "Level must be Standard or Enhanced.");
    }

    [Test]
    public void TheLevelEnhanced_IsValid()
    {
        new ApproveDueDiligenceCommandValidator().Validate(Approve(level: "Enhanced")).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void NoRating_IsRefusedAtRiskRating(string? rating)
    {
        ShouldFailAt(new ApproveDueDiligenceCommandValidator(), Approve(rating: rating), "RiskRating",
            "RiskRating must be a risk rating of the firm.");
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void NoReason_IsRefusedAtRiskRatingReason(string? reason)
    {
        ShouldFailAt(new ApproveDueDiligenceCommandValidator(), Approve(reason: reason), "RiskRatingReason", null);
    }

    [Test]
    public void AReasonOf1001_IsRefused_WithoutTheText()
    {
        var result = new ApproveDueDiligenceCommandValidator().Validate(Approve(reason: Secret + new string('r', 1001)));

        result.Errors.ShouldContain(error => error.PropertyName == "RiskRatingReason");
        result.Errors.ShouldAllBe(error => !error.ErrorMessage.Contains(Secret));
    }

    [TestCase(" ")]
    public void ANoteThatIsSentButEmpty_IsRefusedAtNote(string note)
    {
        ShouldFailAt(new ApproveDueDiligenceCommandValidator(), Approve(note: note), "Note", null);
    }

    [Test]
    public void NoRowVersion_IsRefusedAtRowVersion()
    {
        ShouldFailAt(new ApproveDueDiligenceCommandValidator(), Approve(rowVersion: null), "RowVersion", null);
        ShouldFailAt(new DeclineDueDiligenceCommandValidator(), new DeclineDueDiligenceCommand { Note = "No." }, "RowVersion", null);
        ShouldFailAt(new SubmitDueDiligenceCommandValidator(), new SubmitDueDiligenceCommand(), "RowVersion", null);
    }

    [TestCase(null)]
    [TestCase("")]
    public void ADeclineAndAReturn_WithoutANote_AreRefusedAtNote(string? note)
    {
        ShouldFailAt(new DeclineDueDiligenceCommandValidator(), new DeclineDueDiligenceCommand { Note = note, RowVersion = "AAAAAAAAAAE=" },
            "Note", null);
        ShouldFailAt(new ReturnDueDiligenceCommandValidator(), new ReturnDueDiligenceCommand { Note = note, RowVersion = "AAAAAAAAAAE=" },
            "Note", null);
    }

    [Test]
    public void ACommandWithANote_PrintsTheCustomerAndNotTheNote()
    {
        var id = Guid.NewGuid();

        var printed = new[]
        {
            new ApproveDueDiligenceCommand { CustomerId = id, RiskRatingReason = Secret, Note = Secret, RiskRating = Secret }.ToString(),
            new DeclineDueDiligenceCommand { CustomerId = id, Note = Secret }.ToString(),
            new ReturnDueDiligenceCommand { CustomerId = id, Note = Secret }.ToString()
        };

        printed.ShouldAllBe(text => text.Contains(id.ToString()) && !text.Contains(Secret));
    }

    private static void ShouldFailAt<T>(IValidator<T> validator, T command, string field, string? message)
    {
        var errors = validator.Validate(command).Errors;
        errors.ShouldContain(error => error.PropertyName == field, string.Join("; ", errors.Select(error => error.PropertyName)));
        if (message is not null)
        {
            errors.Where(error => error.PropertyName == field).Select(error => error.ErrorMessage).ShouldBe([message]);
        }
    }
}
