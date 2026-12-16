using System.Text.Json;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-file-and-register R15, R55: the body of a file.</summary>
public class MakeDueDiligenceFileValidatorTests
{
    private static List<(string Property, string Message)> Errors(string? reason, string? copiesJson = null) =>
        new MakeDueDiligenceFileCommandValidator()
            .Validate(new MakeDueDiligenceFileCommand
            {
                CustomerId = Guid.NewGuid(),
                Reason = reason,
                Copies = copiesJson is null ? null : JsonDocument.Parse(copiesJson).RootElement.Clone()
            })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToList();

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AReasonThatIsMissingOrBlank_IsRefusedAtReason(string? reason)
    {
        Errors(reason).ShouldBe([("Reason", DueDiligenceFileExport.ReasonMessage)]);
    }

    [Test]
    public void AReasonOf501_IsRefused_AndTheMessageHoldsNoneOfIt_AndOf500IsTaken()
    {
        var errors = Errors(new string('q', 501));

        errors.ShouldBe([("Reason", DueDiligenceFileExport.ReasonMessage)]);
        errors.ShouldAllBe(error => !error.Message.Contains("qqq"));
        Errors(new string('q', 500)).ShouldBeEmpty();
    }

    [TestCase("true")]
    [TestCase("false")]
    [TestCase("null")]
    public void CopiesTrueFalseOrNull_AreTaken(string copies)
    {
        Errors("Notice.", copies).ShouldBeEmpty();
    }

    [TestCase("1")]
    [TestCase("\"true\"")]
    [TestCase("{}")]
    [TestCase("[true]")]
    public void CopiesOfAnotherValue_AreRefusedAtCopies(string copies)
    {
        Errors("Notice.", copies).ShouldBe([("Copies", MakeDueDiligenceFileCommand.CopiesMessage)]);
    }

    [Test]
    public void WithCopies_IsTrueOnlyForTrue()
    {
        new MakeDueDiligenceFileCommand { Copies = JsonDocument.Parse("true").RootElement.Clone() }.WithCopies.ShouldBeTrue();
        new MakeDueDiligenceFileCommand { Copies = JsonDocument.Parse("false").RootElement.Clone() }.WithCopies.ShouldBeFalse();
        new MakeDueDiligenceFileCommand().WithCopies.ShouldBeFalse();
    }

    [Test]
    public void TheCommand_PrintsTheCustomerOnly()
    {
        var customer = Guid.NewGuid();

        new MakeDueDiligenceFileCommand { CustomerId = customer, Reason = "Notice of the supervisor." }.ToString()
            .ShouldBe($"MakeDueDiligenceFileCommand {{ CustomerId = {customer} }}");
    }
}
