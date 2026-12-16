using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation.Results;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R28, §8.2: the 400s of completing a link that need no verification, each at
/// its field, none with the value sent.</summary>
public class CompleteVerificationLinkValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 23, 15, 0, TimeSpan.Zero);

    private const string CompletedOnMessage =
        "CompletedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    [Test]
    public void ACompletionWithADayAndNoNote_IsValid()
    {
        Validate(Body()).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("21/12/2026")]
    [TestCase("2026-02-30")]
    [TestCase("1899-12-31")]
    [TestCase("2026-12-23")]
    public void ACompletedOnThatIsMissingOrOutOfRange_IsRefused_AtLink(string? day)
    {
        var body = Body();
        body["completedOn"] = day;

        Errors(body).ShouldBe([("Link", CompletedOnMessage)]);
    }

    [Test]
    public void ANoteOver1000Characters_IsRefused_AtNote_AndHoldsNoValue()
    {
        var body = Body();
        body["note"] = "Secret " + new string('n', 1000);

        Errors(body).ShouldBe([("Note", "Note must be 1 to 1,000 characters.")]);
    }

    [Test]
    public void AFieldNoRuleNames_IsRefused_ByTheReader()
    {
        var body = Body();
        body["payerName"] = "NGATA C";

        Should.Throw<JsonException>(() => body.Deserialize<CompleteVerificationLinkCommand>(JsonSerializerOptions.Web));
    }

    [Test]
    public void TheCommand_PrintsTheIdsOnly()
    {
        var body = Body();
        body["note"] = "A private note";
        var command = body.Deserialize<CompleteVerificationLinkCommand>(JsonSerializerOptions.Web)!;

        command.ToString().ShouldNotContain("private");
        command.ToString().ShouldNotContain("2026-12-21");
    }

    private static JsonObject Body() => new() { ["completedOn"] = "2026-12-21", ["note"] = null };

    private static (string Field, string Message)[] Errors(JsonObject body) =>
        Validate(body).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    private static ValidationResult Validate(JsonObject body)
    {
        var command = body.Deserialize<CompleteVerificationLinkCommand>(JsonSerializerOptions.Web)!;
        return new CompleteVerificationLinkCommandValidator(new FixedTime(Now)).Validate(command);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
