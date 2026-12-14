using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-screening R25 to R30: the statuses of a hit, its four actions and the four-eyes rule.</summary>
public class ScreeningHitTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 16, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DueDiligenceActor Taylor = new(7, "Taylor Admin");
    private static readonly DueDiligenceActor Riley = new(8, "Riley Admin");

    private static ScreeningHit NewHit()
    {
        var screening = DueDiligenceScreening.OwnSearch(
            1, 2, 3, 4, PersonParticulars.Create("Sam", null, "Rivers", new DateOnly(1990, 8, 12), null, Today),
            "Searched.", Today, Taylor, At);
        return ScreeningHit.Open(
            screening, null,
            new ScreeningEntry(ScreeningHitKind.PoliticallyExposedPerson, "Sam Rivers", new DateOnly(1961, 5, 2), null,
                "Sample list of prominent public functions", "Sample entry: a former deputy minister.", null),
            At);
    }

    /// <summary>A hit brought to <paramref name="status"/> by Taylor, then Riley for a confirmation.</summary>
    private static ScreeningHit HitIn(ScreeningHitStatus status)
    {
        var hit = NewHit();
        switch (status)
        {
            case ScreeningHitStatus.NotAMatchProposed:
                hit.Dismiss(Taylor, At, "Born 1961, our customer 1990.");
                break;
            case ScreeningHitStatus.NotAMatch:
                hit.Dismiss(Taylor, At, "Born 1961, our customer 1990.");
                hit.Confirm(Riley, At, null);
                break;
            case ScreeningHitStatus.Match:
                hit.Match(Taylor, At, "The entry is our customer.");
                break;
        }

        return hit;
    }

    private static IEnumerable<TestCaseData> Moves()
    {
        var statuses = Enum.GetValues<ScreeningHitStatus>();
        foreach (var status in statuses)
        {
            yield return new TestCaseData("match", status,
                status is ScreeningHitStatus.Open or ScreeningHitStatus.NotAMatchProposed ? ScreeningHitStatus.Match : (ScreeningHitStatus?)null);
            yield return new TestCaseData("dismiss", status,
                status is ScreeningHitStatus.Open ? ScreeningHitStatus.NotAMatchProposed : (ScreeningHitStatus?)null);
            yield return new TestCaseData("confirm", status,
                status is ScreeningHitStatus.NotAMatchProposed ? ScreeningHitStatus.NotAMatch : (ScreeningHitStatus?)null);
            yield return new TestCaseData("reopen", status,
                status is ScreeningHitStatus.Open ? (ScreeningHitStatus?)null : ScreeningHitStatus.Open);
        }
    }

    private static readonly Dictionary<string, string> Verbs = new()
    {
        ["match"] = "matched", ["dismiss"] = "dismissed", ["confirm"] = "confirmed", ["reopen"] = "reopened"
    };

    private static void Act(ScreeningHit hit, string action)
    {
        switch (action)
        {
            case "match": hit.Match(Riley, At.AddHours(1), "A note."); break;
            case "dismiss": hit.Dismiss(Riley, At.AddHours(1), "A note."); break;
            case "confirm": hit.Confirm(Riley, At.AddHours(1), null); break;
            case "reopen": hit.Reopen(Riley, At.AddHours(1), "A note."); break;
        }
    }

    [TestCaseSource(nameof(Moves))]
    public void EachAction_FromEachStatus(string action, ScreeningHitStatus from, ScreeningHitStatus? to)
    {
        // Taylor brought the hit here; Riley acts, so the four-eyes rule never stands in the way.
        var hit = HitIn(from);
        var before = hit.Actions.Count;

        if (to is { } expected)
        {
            Act(hit, action);
            hit.Status.ShouldBe(expected);
            hit.Actions.Count.ShouldBe(before + 1);
        }
        else
        {
            Should.Throw<DueDiligenceStatusException>(() => Act(hit, action)).Message
                .ShouldBe($"The hit is {from} and cannot be {Verbs[action]}.");
            hit.Status.ShouldBe(from);
            hit.Actions.Count.ShouldBe(before);
        }
    }

    [Test]
    public void AConfirmationByThePersonWhoDismissed_IsRefused()
    {
        var hit = HitIn(ScreeningHitStatus.NotAMatchProposed);

        Should.Throw<DueDiligenceStatusException>(() => hit.Confirm(Taylor, At, "Agreed.")).Message
            .ShouldBe("A hit must be confirmed as not a match by someone other than the person who proposed it.");
        hit.Status.ShouldBe(ScreeningHitStatus.NotAMatchProposed);
    }

    [Test]
    public void TheFourEyesRule_ReadsTheLatestDismissal()
    {
        var hit = HitIn(ScreeningHitStatus.NotAMatchProposed);
        hit.Reopen(Taylor, At, "Look again.");
        hit.Dismiss(Riley, At, "Still not our customer.");

        Should.Throw<DueDiligenceStatusException>(() => hit.Confirm(Riley, At, null));
        hit.Confirm(Taylor, At, null);

        hit.Status.ShouldBe(ScreeningHitStatus.NotAMatch);
    }

    [Test]
    public void TheActions_AreKeptInOrder_WithTheNamesOfThatMoment_AndTheNotesTrimmed()
    {
        var hit = NewHit();

        hit.Dismiss(Taylor, At, "  Born 1961, our customer 1990.  ");
        hit.Confirm(Riley, At.AddMinutes(5), null);
        hit.Reopen(new DueDiligenceActor(7, "Taylor Renamed"), At.AddMinutes(9), "A new passport.");
        hit.Match(Riley, At.AddMinutes(12), "The entry is our customer.");

        hit.Actions.Select(action => (action.Action, action.ByUserId, action.ByName, action.At, action.Note)).ShouldBe(
        [
            (ScreeningHitActionKind.Dismissed, (int?)7, "Taylor Admin", At, "Born 1961, our customer 1990."),
            (ScreeningHitActionKind.Confirmed, 8, "Riley Admin", At.AddMinutes(5), null),
            (ScreeningHitActionKind.Reopened, 7, "Taylor Renamed", At.AddMinutes(9), "A new passport."),
            (ScreeningHitActionKind.Matched, 8, "Riley Admin", At.AddMinutes(12), "The entry is our customer.")
        ]);
        hit.Actions.ShouldAllBe(action => action.TenantId == 1);
        hit.IsDecided.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void AMatchADismissalAndAReopening_NeedANote(string? note)
    {
        Should.Throw<DomainException>(() => NewHit().Match(Taylor, At, note));
        Should.Throw<DomainException>(() => NewHit().Dismiss(Taylor, At, note));
        Should.Throw<DomainException>(() => HitIn(ScreeningHitStatus.Match).Reopen(Riley, At, note));
        Should.Throw<DomainException>(() => NewHit().Match(Taylor, At, new string('n', 1001)));
    }

    [Test]
    public void AConfirmation_TakesANoteOrNone()
    {
        var hit = HitIn(ScreeningHitStatus.NotAMatchProposed);

        hit.Confirm(Riley, At, "  Agreed.  ");

        hit.Actions[^1].Note.ShouldBe("Agreed.");
        Should.Throw<DomainException>(() => HitIn(ScreeningHitStatus.NotAMatchProposed).Confirm(Riley, At, "   "));
    }

    [Test]
    public void OnlyNotAMatchAndMatch_AreDecided()
    {
        HitIn(ScreeningHitStatus.Open).IsDecided.ShouldBeFalse();
        HitIn(ScreeningHitStatus.NotAMatchProposed).IsDecided.ShouldBeFalse();
        HitIn(ScreeningHitStatus.NotAMatch).IsDecided.ShouldBeTrue();
        HitIn(ScreeningHitStatus.Match).IsDecided.ShouldBeTrue();
    }

    private static PersonParticulars Particulars(string familyName = "Rivers") =>
        PersonParticulars.Create("Sam", null, familyName, new DateOnly(1990, 8, 12), null, Today);

    private static ScreeningEntry Entry(string detail = "Sample entry: a former deputy minister.", int? score = 40, string listName = "Sample list") =>
        new(ScreeningHitKind.PoliticallyExposedPerson, "Sam Rivers", new DateOnly(1961, 5, 2), null, listName, detail, score);

    /// <summary>A provider screening of <paramref name="familyName"/>, answered.</summary>
    private static DueDiligenceScreening Answered(string familyName = "Rivers")
    {
        var screening = DueDiligenceScreening.Request(
            1, 2, 3, 4, Particulars(familyName), ScreeningTrigger.Repeat, "simulator", null, At);
        screening.Answer("w-SC1", false, At);
        return screening;
    }

    /// <summary>A hit of a provider brought to <paramref name="status"/>.</summary>
    private static ScreeningHit ProviderHitIn(ScreeningHitStatus status)
    {
        var hit = ScreeningHit.Open(Answered(), "w-SE3", Entry(), At);
        switch (status)
        {
            case ScreeningHitStatus.NotAMatchProposed:
                hit.Dismiss(Taylor, At, "Born 1961.");
                break;
            case ScreeningHitStatus.NotAMatch:
                hit.Dismiss(Taylor, At, "Born 1961.");
                hit.Confirm(Riley, At, null);
                break;
            case ScreeningHitStatus.Match:
                hit.Match(Taylor, At, "Our customer.");
                break;
        }

        return hit;
    }

    [TestCase(ScreeningHitStatus.Open)]
    [TestCase(ScreeningHitStatus.NotAMatchProposed)]
    [TestCase(ScreeningHitStatus.NotAMatch)]
    [TestCase(ScreeningHitStatus.Match)]
    public void TheSameEntryForTheSameParticulars_KeepsTheStatus_AndAddsTheResult(ScreeningHitStatus status)
    {
        var hit = ProviderHitIn(status);
        var actions = hit.Actions.Count;
        var later = At.AddDays(30);

        hit.SeenAgain(Answered(), Entry(), Answered().Particulars, later);

        hit.Status.ShouldBe(status);
        hit.Actions.Count.ShouldBe(actions);
        hit.Results.Count.ShouldBe(2);
        hit.LastSeenAt.ShouldBe(later);
        hit.FirstSeenAt.ShouldBe(At);
    }

    [Test]
    public void AnotherScore_ReopensNothing_ButTheHitShowsIt()
    {
        var hit = ProviderHitIn(ScreeningHitStatus.NotAMatch);

        hit.SeenAgain(Answered(), Entry(score: 70), Answered().Particulars, At.AddDays(30));

        hit.Status.ShouldBe(ScreeningHitStatus.NotAMatch);
        hit.Content.Score.ShouldBe(70);
    }

    private static IEnumerable<TestCaseData> Changes()
    {
        foreach (var status in new[] { ScreeningHitStatus.NotAMatchProposed, ScreeningHitStatus.NotAMatch, ScreeningHitStatus.Match })
        {
            yield return new TestCaseData(status, "detail", "The list entry changed.");
            yield return new TestCaseData(status, "list", "The list entry changed.");
            yield return new TestCaseData(status, "particulars", "The screened name or date of birth changed.");
        }
    }

    [TestCaseSource(nameof(Changes))]
    public void AChangedEntryOrChangedParticulars_ReopensTheHit_WithItsNote_AndNoPerson(
        ScreeningHitStatus status, string change, string note)
    {
        var hit = ProviderHitIn(status);
        var entry = change switch
        {
            "detail" => Entry(detail: "Sample entry: a former deputy minister of finance."),
            "list" => Entry(listName: "Another sample list"),
            _ => Entry()
        };
        var screening = change == "particulars" ? Answered("Rivers-Lee") : Answered();

        hit.SeenAgain(screening, entry, Answered().Particulars, At.AddDays(30));

        hit.Status.ShouldBe(ScreeningHitStatus.Open);
        var reopened = hit.Actions[^1];
        (reopened.Action, reopened.ByUserId, reopened.ByName, reopened.Note, reopened.At)
            .ShouldBe((ScreeningHitActionKind.Reopened, (int?)null, (string?)null, note, At.AddDays(30)));
        hit.Content.ShouldBe(entry);
    }

    [Test]
    public void AChangedEntryOfAnOpenHit_KeepsItOpen_WithNoAction()
    {
        var hit = ProviderHitIn(ScreeningHitStatus.Open);

        hit.SeenAgain(Answered(), Entry(detail: "Another detail."), Answered().Particulars, At.AddDays(1));

        hit.Status.ShouldBe(ScreeningHitStatus.Open);
        hit.Actions.ShouldBeEmpty();
        hit.Content.Detail.ShouldBe("Another detail.");
    }
}
