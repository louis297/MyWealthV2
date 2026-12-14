using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation.Results;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-screening R15, §8.2: the 400s of an own search, each at its field, none with the value
/// sent.</summary>
public class RecordOwnSearchValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 1, 33, 0, TimeSpan.Zero);

    private const string SearchedMessage = "Searched is required and must be at most 1,000 characters.";

    private const string SearchedOnMessage =
        "SearchedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    private const string HitsMessage =
        "Hits must list 0 to 20 entries, each with a kind of PoliticallyExposedPerson or Sanctions, a name and a list name of 1 to 200 characters, a detail of 1 to 1,000 characters, and optionally a date of birth as yyyy-MM-dd and a country code.";

    [Test]
    public void ASearchWithNoHit_IsValid()
    {
        Validate(Body()).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ASearchWithTwentyEntries_IsValid()
    {
        var body = Body();
        body["hits"] = new JsonArray(Enumerable.Range(0, 20).Select(_ => (JsonNode?)Entry()).ToArray());

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnEntryWithEveryField_IsValid()
    {
        var entry = Entry();
        entry["dateOfBirth"] = "1961-05-02";
        entry["country"] = "NZ";
        var body = Body();
        body["hits"] = new JsonArray(entry);

        Validate(body).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void SearchedThatIsMissing_IsRefused_AtSearched(string? searched)
    {
        var body = Body();
        body["searched"] = searched;

        Errors(body).ShouldBe([("Searched", SearchedMessage)]);
    }

    [Test]
    public void SearchedOver1000Characters_IsRefused_AtSearched()
    {
        var body = Body();
        body["searched"] = new string('s', 1001);

        Errors(body).ShouldBe([("Searched", SearchedMessage)]);
    }

    [TestCase(null)]
    [TestCase("16/12/2026")]
    [TestCase("2026-02-30")]
    [TestCase("1899-12-31")]
    [TestCase("2026-12-18")]
    public void SearchedOnThatIsMissingOrOutOfBounds_IsRefused_AtSearchedOn(string? searchedOn)
    {
        var body = Body();
        body["searchedOn"] = searchedOn;

        Errors(body).ShouldBe([("SearchedOn", SearchedOnMessage)]);
    }

    [Test]
    public void TheDayAfterToday_IsTaken()
    {
        var body = Body();
        body["searchedOn"] = "2026-12-17";

        Validate(body).IsValid.ShouldBeTrue();
    }

    private static IEnumerable<TestCaseData> WrongEntries()
    {
        yield return new TestCaseData("kind missing", (Action<JsonObject>)(entry => entry.Remove("kind")));
        yield return new TestCaseData("kind unknown", (Action<JsonObject>)(entry => entry["kind"] = "AdverseMedia"));
        yield return new TestCaseData("kind in another case", (Action<JsonObject>)(entry => entry["kind"] = "sanctions"));
        yield return new TestCaseData("kind a number", (Action<JsonObject>)(entry => entry["kind"] = "1"));
        yield return new TestCaseData("name missing", (Action<JsonObject>)(entry => entry.Remove("name")));
        yield return new TestCaseData("name blank", (Action<JsonObject>)(entry => entry["name"] = " "));
        yield return new TestCaseData("name long", (Action<JsonObject>)(entry => entry["name"] = new string('n', 201)));
        yield return new TestCaseData("list missing", (Action<JsonObject>)(entry => entry.Remove("listName")));
        yield return new TestCaseData("list long", (Action<JsonObject>)(entry => entry["listName"] = new string('l', 201)));
        yield return new TestCaseData("detail missing", (Action<JsonObject>)(entry => entry.Remove("detail")));
        yield return new TestCaseData("detail long", (Action<JsonObject>)(entry => entry["detail"] = new string('d', 1001)));
        yield return new TestCaseData("date not a day", (Action<JsonObject>)(entry => entry["dateOfBirth"] = "02/05/1961"));
        yield return new TestCaseData("country unknown", (Action<JsonObject>)(entry => entry["country"] = "XX"));
        yield return new TestCaseData("country lower case", (Action<JsonObject>)(entry => entry["country"] = "nz"));
    }

    [TestCaseSource(nameof(WrongEntries))]
    public void AnEntryOfAWrongShape_IsRefused_AtHits(string description, Action<JsonObject> change)
    {
        var entry = Entry();
        change(entry);
        var body = Body();
        body["hits"] = new JsonArray(entry);

        Errors(body).ShouldBe([("Hits", HitsMessage)], description);
    }

    [Test]
    public void HitsMissingANullEntryOrTwentyOne_AreRefused_AtHits()
    {
        var missing = Body();
        missing.Remove("hits");
        var nullEntry = Body();
        nullEntry["hits"] = new JsonArray((JsonNode?)null);
        var many = Body();
        many["hits"] = new JsonArray(Enumerable.Range(0, 21).Select(_ => (JsonNode?)Entry()).ToArray());

        foreach (var body in new[] { missing, nullEntry, many })
        {
            Errors(body).ShouldBe([("Hits", HitsMessage)]);
        }
    }

    [Test]
    public void NoRowVersion_IsRefused_AtRowVersion()
    {
        var body = Body();
        body.Remove("rowVersion");

        Errors(body).ShouldBe([("RowVersion", "RowVersion is required.")]);
    }

    [Test]
    public void AFieldOfNoRule_IsRefused()
    {
        var body = Body();
        body["score"] = 40;

        Should.Throw<JsonException>(() => body.Deserialize<RecordOwnSearchCommand>(JsonSerializerOptions.Web));
        var entry = Entry();
        entry["score"] = 40;
        var withEntry = Body();
        withEntry["hits"] = new JsonArray(entry);
        Should.Throw<JsonException>(() => withEntry.Deserialize<RecordOwnSearchCommand>(JsonSerializerOptions.Web));
    }

    [Test]
    public void NoMessage_HoldsAValueSent()
    {
        var entry = Entry();
        entry["name"] = "Unforgettable-Name " + new string('x', 200);
        var body = Body();
        body["searched"] = "Secret-Search-Text " + new string('x', 1000);
        body["hits"] = new JsonArray(entry);

        var messages = Validate(body).Errors.Select(error => error.ErrorMessage).ToList();

        messages.ShouldNotBeEmpty();
        messages.ShouldAllBe(message => !message.Contains("Unforgettable") && !message.Contains("Secret-Search"));
    }

    [Test]
    public void TheCommand_PrintsNoValue()
    {
        var command = Body().Deserialize<RecordOwnSearchCommand>(JsonSerializerOptions.Web)!;

        command.ToString().ShouldNotContain("web search");
    }

    private static JsonObject Entry() => new()
    {
        ["kind"] = "PoliticallyExposedPerson",
        ["name"] = "Sam Rivers",
        ["listName"] = "Sample list of prominent public functions",
        ["detail"] = "Sample entry: a former deputy minister."
    };

    private static JsonObject Body() => new()
    {
        ["searched"] = "A web search of the full name with \"minister\" and \"sanctions\".",
        ["searchedOn"] = "2026-12-16",
        ["hits"] = new JsonArray(),
        ["rowVersion"] = "AAAAAAAAB9E="
    };

    private static (string Field, string Message)[] Errors(JsonObject body) =>
        Validate(body).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    private static ValidationResult Validate(JsonObject body)
    {
        var command = body.Deserialize<RecordOwnSearchCommand>(JsonSerializerOptions.Web)!;
        return new RecordOwnSearchCommandValidator(new FixedTime(Now)).Validate(command);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
