using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-screening R20: an answer the platform can store, checked before anything is written.</summary>
public class StorableAnswerTests
{
    private static ScreeningAnswerHit Hit(
        string? id = "w-SE3",
        string? kind = "PoliticallyExposedPerson",
        string? name = "Sam Rivers",
        string? dateOfBirth = "1961-05-02",
        string? country = null,
        string? listName = "Sample list of prominent public functions",
        string? detail = "Sample entry: a former deputy minister.",
        int? score = 40) =>
        new(id, kind, name, dateOfBirth, country, listName, detail, score);

    private static ScreeningAnswer Answer(params ScreeningAnswerHit[] hits) => new("w-SC12", hits, false);

    [Test]
    public void AnAnswerWithNoHit_IsStored()
    {
        var stored = StorableAnswer.Read(new ScreeningAnswer("w-SC12", [], More: true)).ShouldNotBeNull();

        (stored.Reference, stored.More, stored.Hits.Count).ShouldBe(("w-SC12", true, 0));
    }

    [Test]
    public void AHitWithEveryField_IsStoredAsGiven()
    {
        var stored = StorableAnswer.Read(Answer(Hit(country: "NZ"))).ShouldNotBeNull();

        stored.Hits.ShouldBe([(
            "w-SE3",
            new ScreeningEntry(ScreeningHitKind.PoliticallyExposedPerson, "Sam Rivers", new DateOnly(1961, 5, 2), "NZ",
                "Sample list of prominent public functions", "Sample entry: a former deputy minister.", 40))]);
    }

    [Test]
    public void AHitWithOnlyWhatItNeeds_IsStored()
    {
        var stored = StorableAnswer.Read(Answer(Hit(kind: "Sanctions", dateOfBirth: null, detail: null, score: null)))
            .ShouldNotBeNull();

        stored.Hits.Single().Entry.ShouldBe(
            new ScreeningEntry(ScreeningHitKind.Sanctions, "Sam Rivers", null, null, "Sample list of prominent public functions", null, null));
    }

    [Test]
    public void ANameAListNameAndADetail_AreTrimmedAndCut()
    {
        var stored = StorableAnswer.Read(Answer(Hit(
                name: "  " + new string('n', 250) + "  ",
                listName: new string('l', 201),
                detail: "  " + new string('d', 1100))))
            .ShouldNotBeNull();

        var entry = stored.Hits.Single().Entry;
        entry.Name.ShouldBe(new string('n', 200));
        entry.ListName.ShouldBe(new string('l', 200));
        entry.Detail.ShouldBe(new string('d', 1000));
    }

    [Test]
    public void ABlankDetail_IsNone()
    {
        StorableAnswer.Read(Answer(Hit(detail: "   "))).ShouldNotBeNull().Hits.Single().Entry.Detail.ShouldBeNull();
    }

    [Test]
    public void FiftyHits_AreStored_AndFiftyOneAreNot()
    {
        var fifty = Enumerable.Range(1, 50).Select(index => Hit(id: $"w-SE{index}")).ToArray();
        var fiftyOne = Enumerable.Range(1, 51).Select(index => Hit(id: $"w-SE{index}")).ToArray();

        StorableAnswer.Read(Answer(fifty)).ShouldNotBeNull().Hits.Count.ShouldBe(50);
        StorableAnswer.Read(Answer(fiftyOne)).ShouldBeNull();
    }

    private static IEnumerable<TestCaseData> NotStorable()
    {
        yield return new TestCaseData("no reference", new ScreeningAnswer(null, [], false));
        yield return new TestCaseData("an empty reference", new ScreeningAnswer("", [], false));
        yield return new TestCaseData("a long reference", new ScreeningAnswer(new string('r', 101), [], false));
        yield return new TestCaseData("no id", Answer(Hit(id: null)));
        yield return new TestCaseData("an empty id", Answer(Hit(id: "")));
        yield return new TestCaseData("a long id", Answer(Hit(id: new string('i', 101))));
        yield return new TestCaseData("an id twice", Answer(Hit(), Hit()));
        yield return new TestCaseData("an unknown kind", Answer(Hit(kind: "AdverseMedia")));
        yield return new TestCaseData("a kind in another case", Answer(Hit(kind: "sanctions")));
        yield return new TestCaseData("a kind as a number", Answer(Hit(kind: "1")));
        yield return new TestCaseData("no kind", Answer(Hit(kind: null)));
        yield return new TestCaseData("no name", Answer(Hit(name: null)));
        yield return new TestCaseData("a blank name", Answer(Hit(name: "  ")));
        yield return new TestCaseData("no list name", Answer(Hit(listName: null)));
        yield return new TestCaseData("a date that is not a day", Answer(Hit(dateOfBirth: "1961-02-30")));
        yield return new TestCaseData("a date in another form", Answer(Hit(dateOfBirth: "02/05/1961")));
        yield return new TestCaseData("an unknown country", Answer(Hit(country: "XX")));
        yield return new TestCaseData("a score over 100", Answer(Hit(score: 101)));
        yield return new TestCaseData("a score under 0", Answer(Hit(score: -1)));
    }

    [TestCaseSource(nameof(NotStorable))]
    public void AnAnswerOutsideTheShape_IsStoredInNoPart(string description, ScreeningAnswer answer)
    {
        StorableAnswer.Read(answer).ShouldBeNull(description);
    }
}
