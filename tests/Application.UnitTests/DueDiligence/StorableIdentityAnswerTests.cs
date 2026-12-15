using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R20: the answer the platform can store, and each thing outside it.</summary>
public class StorableIdentityAnswerTests
{
    private static IdentityCheckAnswerResult Result(
        string? source = "Sample passport register",
        string? name = "Matched",
        string? dateOfBirth = "Matched",
        string? document = "Matched",
        string? detail = null) =>
        new(source, name, dateOfBirth, document, detail);

    private static IdentityCheckAnswer Answer(params IdentityCheckAnswerResult[] results) => new("w-IC7", results);

    [Test]
    public void AnAnswerWithTwoResults_IsStored_InItsOrder()
    {
        var stored = StorableIdentityAnswer.Read(
            Answer(Result("Sample credit file", document: "NotChecked"), Result(name: "NotMatched", detail: "Name differs.")),
            withDocument: true);

        stored.ShouldNotBeNull();
        stored.Reference.ShouldBe("w-IC7");
        stored.Results.ShouldBe([
            new IdentityCheckFinding("Sample credit file", IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotChecked, null),
            new IdentityCheckFinding("Sample passport register", IdentityCheckOutcome.NotMatched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, "Name differs.")
        ]);
    }

    [Test]
    public void AnAnswerWithNoResult_IsAValidAnswer()
    {
        StorableIdentityAnswer.Read(Answer(), withDocument: false)!.Results.ShouldBeEmpty();
    }

    [Test]
    public void TenResults_AreStored_AndElevenAreNot()
    {
        var ten = Enumerable.Range(0, 10).Select(index => Result($"Source {index}")).ToArray();
        var eleven = Enumerable.Range(0, 11).Select(index => Result($"Source {index}")).ToArray();

        StorableIdentityAnswer.Read(Answer(ten), withDocument: true)!.Results.Count.ShouldBe(10);
        StorableIdentityAnswer.Read(Answer(eleven), withDocument: true).ShouldBeNull();
    }

    [Test]
    public void ASourceAndADetail_AreTrimmed_AndCut()
    {
        var stored = StorableIdentityAnswer.Read(
            Answer(Result("  " + new string('s', 250) + "  ", detail: "  " + new string('d', 600))), withDocument: true)!;

        var result = stored.Results.ShouldHaveSingleItem();
        result.Source.ShouldBe(new string('s', 200));
        result.Detail.ShouldBe(new string('d', 500));
    }

    [Test]
    public void ABlankDetail_IsNoDetail()
    {
        StorableIdentityAnswer.Read(Answer(Result(detail: "   ")), withDocument: true)!.Results.Single().Detail.ShouldBeNull();
    }

    private static IEnumerable<TestCaseData> NotStorable()
    {
        yield return new TestCaseData(new IdentityCheckAnswer(null, []), true).SetName("NoReference_IsNotStored");
        yield return new TestCaseData(new IdentityCheckAnswer("", []), true).SetName("AnEmptyReference_IsNotStored");
        yield return new TestCaseData(new IdentityCheckAnswer(new string('r', 101), []), true).SetName("AReferenceOver100_IsNotStored");
        yield return new TestCaseData(Answer(Result(source: null)), true).SetName("NoSource_IsNotStored");
        yield return new TestCaseData(Answer(Result(source: "   ")), true).SetName("ABlankSource_IsNotStored");
        yield return new TestCaseData(Answer(Result(), Result()), true).SetName("ASourceNamedTwice_IsNotStored");
        yield return new TestCaseData(Answer(Result(source: "A "), Result(source: " A")), true).SetName("ASourceNamedTwiceOnceTrimmed_IsNotStored");
        yield return new TestCaseData(Answer(Result(name: null)), true).SetName("NoNameOutcome_IsNotStored");
        yield return new TestCaseData(Answer(Result(name: "matched")), true).SetName("AnOutcomeInAnotherCase_IsNotStored");
        yield return new TestCaseData(Answer(Result(dateOfBirth: "Partial")), true).SetName("AnUnknownOutcome_IsNotStored");
        yield return new TestCaseData(Answer(Result(document: "1")), true).SetName("AnOutcomeAsANumber_IsNotStored");
        yield return new TestCaseData(Answer(Result(document: "Matched")), false).SetName("ADocumentResult_ForACheckWithNoDocument_IsNotStored");
        yield return new TestCaseData(Answer(Result(document: "NotMatched")), false).SetName("ADocumentNotMatched_ForACheckWithNoDocument_IsNotStored");
    }

    [TestCaseSource(nameof(NotStorable))]
    public void AnAnswerOutsideTheShape_IsNotStored(IdentityCheckAnswer answer, bool withDocument)
    {
        StorableIdentityAnswer.Read(answer, withDocument).ShouldBeNull();
    }

    [Test]
    public void ADocumentNotChecked_ForACheckWithNoDocument_IsStored()
    {
        StorableIdentityAnswer.Read(Answer(Result(document: "NotChecked")), withDocument: false).ShouldNotBeNull();
    }
}
