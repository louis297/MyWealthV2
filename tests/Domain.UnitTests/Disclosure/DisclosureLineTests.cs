using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.Enums.DisclosureSection;
using static MyWealthV2.Domain.UnitTests.Disclosure.DisclosureStatements;

namespace MyWealthV2.Domain.UnitTests.Disclosure;

/// <summary>Advice-disclosure R17 to R22: the record that a person of the firm gave a Customer disclosure.</summary>
public class DisclosureLineTests
{
    /// <summary>The versions were written on 2026-12-21, and the lines are recorded on 2026-12-23.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 4, 10, 0, TimeSpan.Zero);

    private static readonly DateOnly Given = new(2026, 12, 23);

    private static readonly DateOnly Latest = new(2026, 12, 24);

    private static readonly AdvicePerson Alex = new(21, "Alex Adviser");

    private static readonly DisclosureLineContent First = new()
    {
        GivenOn = Given,
        Channel = AdviceChannel.Email,
        InWriting = true,
        StatementVersion = 1,
        Sections = [Fees, Products],
        NamesAdviser = true,
        AdviserVersion = 1
    };

    [Test]
    public void ALine_KeepsWhatWasGiven_AndWhoRecordedIt()
    {
        var line = Record(First with { Note = "  By email. " });

        (line.TenantId, line.CustomerId, line.GivenOn, line.Channel).ShouldBe((TenantId, 31, Given, AdviceChannel.Email));
        (line.InWriting, line.WrittenOffered, line.Note).ShouldBe((true, null, "By email."));
        line.SectionsInOrder().ShouldBe([Products, Fees]);
        (line.StatementVersion!.Number, line.AdviserStatementVersion!.Number, line.AdviserName).ShouldBe((1, 1, "Alex Adviser"));
        (line.RecordedByUserId, line.RecordedByName, line.RecordedAt).ShouldBe((21, "Alex Adviser", Now));
        line.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void ALineOfSectionsOnly_AndOneOfAnAdviserOnly_AreTaken()
    {
        var sections = First with { NamesAdviser = false, AdviserVersion = null };
        var adviser = First with { StatementVersion = null, Sections = [] };

        Refused(sections).ShouldBeEmpty();
        Refused(adviser).ShouldBeEmpty();
        var line = DisclosureLine.Record(Customer(), sections, Statement(), null, null, Alex, Now);
        (line.Sections.Count, line.AdviserStatementVersion, line.AdviserName).ShouldBe((2, null, null));
        DisclosureLine.Record(Customer(), adviser, null, AdviserStatement(), "Alex Adviser", Alex, Now).Sections.ShouldBeEmpty();
    }

    [Test]
    public void AToldLine_SaysWhetherItWasOfferedInWriting()
    {
        Refused(First with { InWriting = false, WrittenOffered = false }).ShouldBeEmpty();
        Refused(First with { InWriting = false, WrittenOffered = true }).ShouldBeEmpty();
        Refused(First with { InWriting = false }).ShouldBe(["WrittenOffered"]);
        Refused(First with { WrittenOffered = true }).ShouldBe(["WrittenOffered"]);
        Refused(First with { WrittenOffered = false }).ShouldBe(["WrittenOffered"]);
        Refused(First with { InWriting = null }).ShouldBe(["InWriting"]);
        Record(First with { InWriting = false, WrittenOffered = true }).WrittenOffered.ShouldBe(true);
    }

    [Test]
    public void TheDayAndTheChannel_AreRequired_AndTheDayIsWithinItsRange()
    {
        Refused(First with { GivenOn = null }).ShouldBe(["GivenOn"]);
        Refused(First with { GivenOn = Latest }).ShouldBeEmpty();
        Refused(First with { GivenOn = Latest.AddDays(1) }).ShouldBe(["GivenOn"]);
        Refused(First with { GivenOn = new DateOnly(1900, 1, 1) }).ShouldBeEmpty();
        Refused(First with { GivenOn = new DateOnly(1899, 12, 31) }).ShouldBe(["GivenOn"]);
        Refused(First with { Channel = null }).ShouldBe(["Channel"]);
    }

    [Test]
    public void SectionsAndTheirVersion_ComeTogether_AndALineNamesSomething()
    {
        Refused(First with { StatementVersion = null }).ShouldBe(["StatementVersion"]);
        Refused(First with { Sections = [] }).ShouldBe(["StatementVersion"]);
        Refused(First with { Sections = [Fees, Fees] }).ShouldBe(["Sections"]);
        Refused(First with { Sections = [Fees, null] }).ShouldBe(["Sections"]);
        Refused(First with { AdviserVersion = null }).ShouldBe(["AdviserVersion"]);
        Refused(First with { NamesAdviser = false }).ShouldBe(["AdviserVersion"]);
        Refused(First with { StatementVersion = null, Sections = [], NamesAdviser = false, AdviserVersion = null })
            .ShouldBe(["Sections"]);
    }

    [Test]
    public void ANote_HasAtMost1000Characters()
    {
        Refused(First with { Note = $" {new string('a', 1000)} " }).ShouldBeEmpty();
        Refused(First with { Note = new string('a', 1001) }).ShouldBe(["Note"]);
        Record(First with { Note = "  " }).Note.ShouldBeNull();
    }

    [Test]
    public void AVersionThatDoesNotExist_AndASectionWithNoTextInIt_AreRefused()
    {
        Against(First, Statement(), AdviserStatement()).ShouldBeEmpty();
        Against(First, null, AdviserStatement()).ShouldBe(["StatementVersion"]);
        Against(First, Statement(), null).ShouldBe(["AdviserVersion"]);
        Against(First with { Sections = [Fees, Reliability] }, Statement(), AdviserStatement()).ShouldBe(["Sections"]);
    }

    [Test]
    public void ADayBeforeAVersionWasWritten_IsRefused()
    {
        var early = First with { GivenOn = new DateOnly(2026, 12, 20) };

        Against(early, Statement(), AdviserStatement()).ShouldBe(["GivenOn"]);
        Against(early with { NamesAdviser = false, AdviserVersion = null }, Statement(), null).ShouldBe(["GivenOn"]);
        Against(early with { Sections = [], StatementVersion = null }, null, AdviserStatement()).ShouldBe(["GivenOn"]);
        Against(First with { GivenOn = new DateOnly(2026, 12, 21) }, Statement(), AdviserStatement()).ShouldBeEmpty();
    }

    [Test]
    public void TheDayOfAVersionWrittenOnAMorning_IsTheDayInNewZealand()
    {
        // 09:00 on 22 December in New Zealand, and 20:00 on 21 December in UTC.
        var morning = new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
        var statement = WrittenAt(Write(null, Six), morning);
        var adviser = Adviser(21, null, morning);
        var early = First with { GivenOn = new DateOnly(2026, 12, 21) };

        Against(early with { NamesAdviser = false, AdviserVersion = null }, statement, null).ShouldBe(["GivenOn"]);
        Against(early with { Sections = [], StatementVersion = null }, null, adviser).ShouldBe(["GivenOn"]);
        Against(First with { GivenOn = new DateOnly(2026, 12, 22) }, statement, adviser).ShouldBeEmpty();
    }

    [Test]
    public void WhatIsRefused_IsNeverALine()
    {
        Should.Throw<DomainException>(() => Record(First with { Channel = null })).Message
            .ShouldBe(DisclosureLineContent.ChannelMessage);
        Should.Throw<DomainException>(() => Record(First with { Sections = [Reliability] })).Message
            .ShouldBe(DisclosureLineContent.SectionsMessage);
        Should.Throw<DomainException>(
            () => DisclosureLine.Record(Person(UserRole.Adviser, 31), First, Statement(), AdviserStatement(), "Alex", Alex, Now));
        Should.Throw<DomainException>(
            () => DisclosureLine.Record(Customer(), First, Statement(8), AdviserStatement(), "Alex", Alex, Now));
    }

    [Test]
    public void AnAcknowledgement_IsAddedOnce_AndChangesNothingElse()
    {
        var line = Record(First);

        line.Acknowledge(Latest, AdviceChannel.Phone, "  Received, thank you. ", new AdvicePerson(3, "Tess Admin"), Now.AddHours(1));

        (line.AcknowledgedOn, line.AcknowledgedChannel, line.AcknowledgementNote)
            .ShouldBe((Latest, AdviceChannel.Phone, "Received, thank you."));
        (line.AcknowledgedByUserId, line.AcknowledgedByName, line.AcknowledgedAt).ShouldBe((3, "Tess Admin", Now.AddHours(1)));
        (line.GivenOn, line.Channel, line.RecordedByName, line.IsInForce).ShouldBe((Given, AdviceChannel.Email, "Alex Adviser", true));
        line.AcknowledgementRefusal(Latest).ShouldBe(
            new DisclosureRefusal("Acknowledgement", "The disclosure line has an acknowledgement."));
        Should.Throw<DomainException>(() => line.Acknowledge(Latest, AdviceChannel.Phone, null, Alex, Now));
        line.AcknowledgedByName.ShouldBe("Tess Admin");
    }

    [Test]
    public void TheDayOfAnAcknowledgement_IsNotBeforeTheLine_AndNotAfterTomorrow()
    {
        var line = Record(First);

        line.AcknowledgementRefusal(Given).ShouldBeNull();
        (line.AcknowledgementRefusal(Given.AddDays(-1))?.Field).ShouldBe("AcknowledgedOn");
        Should.Throw<DomainException>(() => line.Acknowledge(Given.AddDays(-1), AdviceChannel.Email, null, Alex, Now));
        Should.Throw<DomainException>(() => line.Acknowledge(Latest.AddDays(1), AdviceChannel.Email, null, Alex, Now));
        Should.Throw<DomainException>(() => line.Acknowledge(Given, AdviceChannel.Email, new string('a', 1001), Alex, Now));
        line.AcknowledgedOn.ShouldBeNull();
    }

    [Test]
    public void AWithdrawnLine_KeepsWhatItHad_AndTakesNothingMore()
    {
        var line = Record(First);
        line.Acknowledge(Given, AdviceChannel.Email, null, Alex, Now);

        line.Withdraw(" Recorded under the wrong customer. ", Alex, Now.AddDays(2));

        (line.WithdrawnByUserId, line.WithdrawnByName, line.WithdrawnAt, line.WithdrawalNote)
            .ShouldBe((21, "Alex Adviser", Now.AddDays(2), "Recorded under the wrong customer."));
        (line.IsInForce, line.AcknowledgedOn, line.Sections.Count).ShouldBe((false, Given, 2));
        (line.StatusRefusal()?.Field).ShouldBe("Status");
        (line.AcknowledgementRefusal(Given)?.Field).ShouldBe("Status");
        Should.Throw<DomainException>(() => line.Withdraw("Again.", Alex, Now));
        Should.Throw<DomainException>(() => line.Acknowledge(Given, AdviceChannel.Email, null, Alex, Now));
    }

    [Test]
    public void AWithdrawal_NeedsANote()
    {
        var line = Record(First);

        foreach (var note in new[] { null, " ", new string('a', 1001) })
        {
            Should.Throw<DomainException>(() => line.Withdraw(note, Alex, Now)).Message
                .ShouldBe("Note is required and must be at most 1000 characters.");
        }

        line.IsInForce.ShouldBeTrue();
    }

    private static DisclosureLine Record(DisclosureLineContent content) =>
        DisclosureLine.Record(
            Customer(), content, Statement(), content.NamesAdviser ? AdviserStatement() : null, "Alex Adviser", Alex, Now);

    private static DisclosureStatementVersion Statement(int tenantId = TenantId)
    {
        var version = DisclosureStatementVersion.Write(tenantId, Of(Six), null);
        version.Created = new DateTimeOffset(2026, 12, 21, 10, 59, 0, TimeSpan.Zero);
        return version;
    }

    private static AdviserStatementVersion AdviserStatement() => AdviserStatementVersion.Write(
        Person(UserRole.Adviser, 21), new AdviserStatementContent(true, null, true), null, new AdvicePerson(3, "Tess Admin"),
        new DateTimeOffset(2026, 12, 21, 3, 0, 0, TimeSpan.Zero));

    private static User Customer() => Person(UserRole.Customer, 31);

    private static string[] Refused(DisclosureLineContent content) =>
        content.Refusals(Latest).Select(refusal => refusal.Field).ToArray();

    private static string[] Against(
        DisclosureLineContent content, DisclosureStatementVersion? statement, AdviserStatementVersion? adviserStatement) =>
        content.RefusalsAgainst(statement, adviserStatement).Select(refusal => refusal.Field).ToArray();
}
