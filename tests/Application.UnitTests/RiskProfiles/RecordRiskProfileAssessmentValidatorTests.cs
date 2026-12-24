using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.RiskProfiles;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RiskProfiles;

/// <summary>Risk-profiles R21, R22, R24 and R35: the version, the stated day and the note of an assessment, with a fixed clock,
/// and what the request log prints.</summary>
public class RecordRiskProfileAssessmentValidatorTests
{
    private const string StatedOnMessage =
        "StatedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    private static readonly DateTimeOffset Now = new(2026, 12, 23, 23, 59, 0, TimeSpan.Zero);

    [TestCase("1900-01-01")]
    [TestCase("2026-12-23")]
    [TestCase("2026-12-24")]
    public void AStatedDay_From1900_ToTheDayAfterTheCurrentUtcDay_IsTaken(string day)
    {
        Errors(With("statedOn", day)).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("1899-12-31")]
    [TestCase("2026-12-25")]
    [TestCase("2026-02-30")]
    [TestCase("23/12/2026")]
    [TestCase("2026-12-23T00:00:00Z")]
    public void AnyOtherStatedDay_IsRefused(string? day)
    {
        Errors(With("statedOn", day)).ShouldBe([("StatedOn", StatedOnMessage)]);
    }

    [Test]
    public void AVersion_IsRequired()
    {
        Errors(With("questionnaireVersion", null)).ShouldBe(
            [(
                "QuestionnaireVersion",
                "QuestionnaireVersion must be the current version of the firm's risk questionnaire, or an earlier version for answers given on or before the day the version after it was written.")]);
    }

    [Test]
    public void ANote_IsNone_OrAtMost1000CharactersAfterTrimming()
    {
        Errors(With("note", null)).ShouldBeEmpty();
        Errors(With("note", "")).ShouldBeEmpty();
        Errors(With("note", $" {new string('x', 1000)} ")).ShouldBeEmpty();
        Errors(With("note", new string('x', 1001))).ShouldBe([("Note", "Note must be at most 1000 characters.")]);
    }

    [Test]
    public void TheText_OfTheCommand_NamesTheCustomer_AndNoValue()
    {
        var customerId = Guid.NewGuid();
        var body = With("note", "NOTE-SECRET");
        body["profile"] = "PROFILE-SECRET";
        body["reason"] = "REASON-SECRET";

        Command(body).For(customerId).ToString()
            .ShouldBe($"RecordRiskProfileAssessmentCommand {{ CustomerId = {customerId} }}");
    }

    private static JsonObject With(string field, string? value)
    {
        var body = new JsonObject { ["questionnaireVersion"] = 1, ["statedOn"] = "2026-12-23", ["answers"] = new JsonArray() };
        body[field] = value;
        return body;
    }

    private static RecordRiskProfileAssessmentCommand Command(JsonObject body) =>
        body.Deserialize<RecordRiskProfileAssessmentCommand>(JsonSerializerOptions.Web)!;

    private static List<(string, string)> Errors(JsonObject body) =>
        new RecordRiskProfileAssessmentCommandValidator(new FixedTime()).Validate(Command(body)).Errors
            .Select(error => (error.PropertyName, error.ErrorMessage)).ToList();

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
