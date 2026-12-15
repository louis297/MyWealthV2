using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation.Results;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R10 to R12, §8.2: the 400s of asking for a check that need no record, each at
/// its field, none with the value sent.</summary>
public class AskIdentityCheckValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 2, 10, 0, TimeSpan.Zero);

    private const string ConsentMessage = "Consent must give the day it was given and how.";

    private const string RowVersionMessage = "RowVersion is required.";

    [Test]
    public void ACheckWithADocument_IsValid()
    {
        Validate(Body()).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ACheckWithNoDocument_IsValid_LeftOutOrNull()
    {
        var withNull = Body();
        withNull["document"] = null;
        var leftOut = Body();
        leftOut.Remove("document");

        Validate(withNull).IsValid.ShouldBeTrue();
        Validate(leftOut).IsValid.ShouldBeTrue();
    }

    [TestCase("1900-01-01")]
    [TestCase("2026-12-17")]
    public void AConsentDay_AtEachBound_IsValid(string day)
    {
        var body = Body();
        body["consent"]!["givenOn"] = day;

        Validate(body).IsValid.ShouldBeTrue();
    }

    private static IEnumerable<TestCaseData> WrongConsents()
    {
        yield return new TestCaseData("consent missing", (Action<JsonObject>)(body => body.Remove("consent")));
        yield return new TestCaseData("consent null", (Action<JsonObject>)(body => body["consent"] = null));
        yield return new TestCaseData("no day", (Action<JsonObject>)(body => ((JsonObject)body["consent"]!).Remove("givenOn")));
        yield return new TestCaseData("a day of another form", (Action<JsonObject>)(body => body["consent"]!["givenOn"] = "16/12/2026"));
        yield return new TestCaseData("a day that is not one", (Action<JsonObject>)(body => body["consent"]!["givenOn"] = "2026-02-30"));
        yield return new TestCaseData("a day before 1900", (Action<JsonObject>)(body => body["consent"]!["givenOn"] = "1899-12-31"));
        yield return new TestCaseData("a day two days ahead", (Action<JsonObject>)(body => body["consent"]!["givenOn"] = "2026-12-18"));
        yield return new TestCaseData("no how", (Action<JsonObject>)(body => ((JsonObject)body["consent"]!).Remove("how")));
        yield return new TestCaseData("a blank how", (Action<JsonObject>)(body => body["consent"]!["how"] = "   "));
        yield return new TestCaseData("a how over 500", (Action<JsonObject>)(body => body["consent"]!["how"] = new string('h', 501)));
    }

    [TestCaseSource(nameof(WrongConsents))]
    public void AWrongConsent_IsRefused_AtConsent(string description, Action<JsonObject> change)
    {
        var body = Body();
        change(body);

        Errors(body).ShouldBe([("Consent", ConsentMessage)], description);
    }

    [Test]
    public void AHowOf500Characters_AfterTrimming_IsValid()
    {
        var body = Body();
        body["consent"]!["how"] = "  " + new string('h', 500) + "  ";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ARowVersionThatIsMissing_IsRefused_AtRowVersion()
    {
        var body = Body();
        body.Remove("rowVersion");

        Errors(body).ShouldBe([("RowVersion", RowVersionMessage)]);
    }

    [Test]
    public void AFieldNoRuleNames_IsRefused_ByTheReader()
    {
        var body = Body();
        body["number"] = "LN112233";
        var consent = Body();
        consent["consent"]!["form"] = "4";

        Should.Throw<JsonException>(() => body.Deserialize<AskIdentityCheckCommand>(JsonSerializerOptions.Web));
        Should.Throw<JsonException>(() => consent.Deserialize<AskIdentityCheckCommand>(JsonSerializerOptions.Web));
    }

    [Test]
    public void NoMessage_HoldsTheTextThatWasSent()
    {
        var body = Body();
        body["consent"]!["how"] = "Secret form " + new string('x', 500);

        Validate(body).Errors.ShouldAllBe(error => !error.ErrorMessage.Contains("Secret"));
    }

    [Test]
    public void TheCommand_PrintsTheIdsOnly()
    {
        var command = Body().Deserialize<AskIdentityCheckCommand>(JsonSerializerOptions.Web)!;

        command.ToString().ShouldNotContain("Signed");
        command.ToString().ShouldNotContain("2026-12-16");
        command.Consent!.ToString().ShouldNotContain("Signed");
    }

    private static JsonObject Body() => new()
    {
        ["document"] = "5d2e0000-0000-0000-0000-000000000001",
        ["consent"] = new JsonObject { ["givenOn"] = "2026-12-16", ["how"] = "Signed application form, section 4." },
        ["rowVersion"] = "AAAAAAAAB9E="
    };

    private static (string Field, string Message)[] Errors(JsonObject body) =>
        Validate(body).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    private static ValidationResult Validate(JsonObject body)
    {
        var command = body.Deserialize<AskIdentityCheckCommand>(JsonSerializerOptions.Web)!;
        return new AskIdentityCheckCommandValidator(new FixedTime(Now)).Validate(command);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
