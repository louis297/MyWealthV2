using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-file-and-register R4 to R6: the end of the business relationship of a Customer.</summary>
public class BusinessRelationshipEndTests
{
    private static readonly DateTimeOffset At = new(2027, 8, 16, 1, 5, 0, TimeSpan.Zero);

    private static readonly DateOnly EndedOn = new(2027, 8, 14);

    private static BusinessRelationshipEnd End(string? note = "The customer asked to close.") =>
        BusinessRelationshipEnd.State(7, 42, EndedOn, note, 5, "Riley Admin", At);

    [Test]
    public void State_IsInForce_WithTheDayTheNoteTrimmed_AndWhoAndWhen()
    {
        var id = Guid.NewGuid();

        var end = BusinessRelationshipEnd.State(7, 42, EndedOn, "  The customer asked to close. ", 5, "Riley Admin", At, id);

        end.PublicId.ShouldBe(id);
        end.TenantId.ShouldBe(7);
        end.CustomerId.ShouldBe(42);
        end.EndedOn.ShouldBe(EndedOn);
        end.Note.ShouldBe("The customer asked to close.");
        end.RecordedByUserId.ShouldBe(5);
        end.RecordedByName.ShouldBe("Riley Admin");
        end.RecordedAt.ShouldBe(At);
        end.InForce.ShouldBeTrue();
        end.WithdrawnByUserId.ShouldBeNull();
        end.WithdrawnByName.ShouldBeNull();
        end.WithdrawnAt.ShouldBeNull();
        end.WithdrawalNote.ShouldBeNull();
    }

    [Test]
    public void State_WithoutAPublicId_GetsOne()
    {
        End().PublicId.ShouldNotBe(Guid.Empty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void State_RefusesNoNote(string? note)
    {
        Should.Throw<DomainException>(() => End(note)).Message.ShouldBe(BusinessRelationshipEnd.NoteMessage);
    }

    [Test]
    public void State_TakesANoteOf1000_AndRefusesOneOf1001()
    {
        End(new string('n', 1000)).Note.Length.ShouldBe(1000);

        Should.Throw<DomainException>(() => End(new string('n', 1001))).Message.ShouldBe(BusinessRelationshipEnd.NoteMessage);
    }

    [Test]
    public void Withdraw_KeepsWhoWhenAndTheNoteTrimmed_AndIsNoLongerInForce()
    {
        var end = End();
        var later = At.AddDays(30);

        end.Withdraw(9, "Taylor Admin", later, "  The customer came back. ");

        end.InForce.ShouldBeFalse();
        end.WithdrawnByUserId.ShouldBe(9);
        end.WithdrawnByName.ShouldBe("Taylor Admin");
        end.WithdrawnAt.ShouldBe(later);
        end.WithdrawalNote.ShouldBe("The customer came back.");
        end.EndedOn.ShouldBe(EndedOn);
        end.Note.ShouldBe("The customer asked to close.");
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void Withdraw_RefusesNoNote_AndStaysInForce(string? note)
    {
        var end = End();

        Should.Throw<DomainException>(() => end.Withdraw(9, "Taylor Admin", At, note)).Message
            .ShouldBe(BusinessRelationshipEnd.NoteMessage);
        end.InForce.ShouldBeTrue();
    }

    [Test]
    public void Withdraw_Twice_IsRefused_AndKeepsTheFirst()
    {
        var end = End();
        end.Withdraw(9, "Taylor Admin", At, "Wrong day.");

        Should.Throw<DomainException>(() => end.Withdraw(5, "Riley Admin", At.AddDays(1), "Again.")).Message
            .ShouldBe(BusinessRelationshipEnd.WithdrawnMessage);
        end.WithdrawnByName.ShouldBe("Taylor Admin");
        end.WithdrawalNote.ShouldBe("Wrong day.");
    }

    [Test]
    public void OneCanStateAndWithdraw_TheSamePerson()
    {
        var end = End();

        end.Withdraw(5, "Riley Admin", At, "Wrong day.");

        end.WithdrawnByUserId.ShouldBe(end.RecordedByUserId);
    }
}
