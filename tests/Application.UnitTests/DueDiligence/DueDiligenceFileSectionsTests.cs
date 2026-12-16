using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Application.Users;
using MyWealthV2.Application.Users.RelationshipEnds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.DueDiligence.DueDiligenceFileFixture;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-file-and-register R16, R19, R25 to R31: sections 3 to 9 of a file, and what is never in it.</summary>
public class DueDiligenceFileSectionsTests
{
    [Test]
    public void PartiesAndEvidence_PrintEachDocument_WithItsCopiesNumbered_AndEachVerificationNumbered()
    {
        var texts = Texts(Build(), 3);

        texts.ShouldContain("Casey Ngata, Person");
        texts.ShouldContain("Documents");
        texts.ShouldContain("Passport");
        texts.ShouldContain("Group: Primary");
        texts.ShouldContain("Issuing country: New Zealand");
        texts.ShouldContain("Number: ****4321");
        texts.ShouldContain("Issued: 2020-01-10");
        texts.ShouldContain("Expires: 2030-01-10");
        texts.ShouldContain("Certification: Not provided");
        texts.ShouldContain("Recorded: 2026-12-14 02:00 UTC by Taylor Admin");
        texts.ShouldContain("A verification rests on it: Yes");
        texts.ShouldContain("Copy 01: image/jpeg, 120000 bytes, SHA-256 ab12cd, uploaded 2026-12-14 02:00 UTC by Taylor Admin");
        texts.ShouldContain("Copy 02: application/pdf, 300000 bytes, SHA-256 ef34ab, uploaded 2027-03-20 04:00 UTC by Taylor Admin");
        texts.ShouldContain("SaleAgreement");
        texts.ShouldContain("Description: Sale of a business");
        texts.ShouldContain("Verifications");
        texts.ShouldContain("V1, Documentary");
        texts.ShouldContain("Verifies: Name, DateOfBirth");
        texts.ShouldContain("Verified values: First name Casey; Family name Ngata; Date of birth 1988-04-02");
        texts.ShouldContain("Still matches the particulars: Yes");
        texts.ShouldContain("Documents: Passport");
        texts.ShouldContain("Verified on: 2026-12-14");
        texts.ShouldContain("Note: Original sighted.");
        texts.ShouldContain("Verified by: Taylor Admin, recorded 2026-12-14 02:00 UTC");
        texts.ShouldContain("Identity checks");
    }

    [Test]
    public void InAnArchive_EachCopySaysItsNameThere_OrThatItCouldNotBeRead()
    {
        var copies = new FileArchiveCopies(new HashSet<Guid> { PassportCopyId }, 1);

        var texts = Texts(Build(copies: copies), 3);

        texts.ShouldContain(text => text.StartsWith("Copy 01:", StringComparison.Ordinal)
                                    && text.EndsWith($"; in the archive as copies/01-Passport-{PassportCopyId:D}.jpg", StringComparison.Ordinal));
        texts.ShouldContain(text => text.StartsWith("Copy 02:", StringComparison.Ordinal)
                                    && text.EndsWith("; Not in this archive: the stored copy could not be read", StringComparison.Ordinal));
    }

    [Test]
    public void CopiesOf_NumbersTheCopiesInTheOrderOfSection3_WithTheirNamesInTheArchive()
    {
        DueDiligenceFile.CopiesOf(Items()).Select(copy => (copy.Number, copy.ArchiveName)).ShouldBe([
            (1, $"copies/01-Passport-{PassportCopyId:D}.jpg"),
            (2, $"copies/02-SaleAgreement-{AgreementCopyId:D}.pdf")
        ]);
    }

    [Test]
    public void Screening_PrintsTheProvider_AndSaysWhenThereIsNoScreeningOrHit()
    {
        var texts = Texts(Build(), 4);

        texts.ShouldContain("Provider: simulator (New Zealand)");
        texts.ShouldContain("Approval waits for an answer: Yes");
        texts.ShouldContain("Screened again: Every 30 days");
        texts.ShouldContain("Record screened: Yes");
        texts.ShouldContain("Screenings");
        texts.ShouldContain("Hits");
        texts.Count(text => text == "None.").ShouldBe(2);
    }

    [Test]
    public void Review_PrintsTheReadAndEveryReasonNumbered_AndTheExpiredDocumentsSentence()
    {
        var texts = Texts(Build(), 5);

        texts.ShouldContain("Approved submission: 2");
        texts.ShouldContain("Due: No");
        texts.ShouldContain("Overdue: No");
        texts.ShouldContain("Last reviewed: 2027-03-22 04:00 UTC");
        texts.ShouldContain("Next review: 2028-03-22");
        texts.ShouldContain("Last checked by the platform: 2027-06-03 00:12 UTC");
        texts.ShouldContain("R1, ScheduledReview, Closed");
        texts.ShouldContain("Detail: The review day 2027-03-16 came");
        texts.ShouldContain("Raised: 2027-03-16 02:00 UTC by the platform");
        texts.ShouldContain("Raised against submission: 1");
        texts.ShouldContain("Answered by submission: 2");
        texts.ShouldContain("Closed: Approval, 2027-03-22 04:00 UTC by Riley Admin");
        texts.ShouldContain("Expired documents. An expired document is information and raises no reason.");
    }

    [Test]
    public void RestrictionsAndTheRelationship_PrintEachRestrictionAndEachEnd_AndTheKeepUntilDay()
    {
        var end = new RelationshipEndDto(
            Guid.NewGuid(), new DateOnly(2027, 8, 14), "The customer asked to close.",
            new RelationshipEndPersonDto(Riley.Id, Riley.Name), new DateTimeOffset(2027, 8, 16, 1, 5, 0, TimeSpan.Zero), null);
        var items = Items(
            customer: Customer(new CustomerRelationshipDto(new DateOnly(2027, 8, 14), new DateOnly(2032, 8, 14))),
            ends: [end]);

        var texts = Texts(Build(items), 6);

        texts.ShouldContain("Reason: Looking at a large deposit.");
        texts.ShouldContain("Set: 2027-02-01 00:00 UTC by Taylor Admin");
        texts.ShouldContain("Lifted: 2027-02-03 00:00 UTC by Riley Admin: Source confirmed.");
        texts.ShouldContain("Ended on: 2027-08-14");
        texts.ShouldContain("Note: The customer asked to close.");
        texts.ShouldContain("Stated: 2027-08-16 01:05 UTC by Riley Admin");
        texts.ShouldContain("Withdrawn: Not withdrawn");
        texts.ShouldContain("Keep until: 2032-08-14");
        Texts(Build(items), 9).ShouldContain(
            "Keep until is the day through which the firm keeps these records under its own setting, counted from the day it recorded that the relationship ended. The platform removes nothing on that day.");
    }

    [Test]
    public void WithoutAnEnd_TheSectionSaysSo_AndSection9LeavesOutTheKeepUntilSentence()
    {
        Texts(Build(), 6).ShouldContain("The business relationship has not been recorded as ended.");
        Texts(Build(), 9).ShouldNotContain(text => text.StartsWith("Keep until", StringComparison.Ordinal));
    }

    [Test]
    public void AccountMonitoring_PrintsEachAlertAndItsClosing_AndTheSentence_AndNoSuspicionRecord()
    {
        var content = Build();
        var texts = Texts(content, 7);

        texts.ShouldContain("RaisedByPerson, raised 2027-01-20 00:00 UTC");
        texts.ShouldContain("Raised by: Adviser A: Asked how to pay in cash.");
        texts.ShouldContain("Closed: Explained, 2027-01-25 00:00 UTC by Taylor Admin: Talked to the customer.");
        texts.ShouldContain("An alert says that two things the platform holds differ, or that a person wrote a note. It is not a finding about the customer.");
        var all = AllText(content);
        all.ShouldNotContain("5e5e5e5e", Case.Insensitive);
        all.ShouldNotContain("suspicion", Case.Insensitive);
    }

    [Test]
    public void FilesMadeBefore_PrintEachRecord()
    {
        var texts = Texts(Build(), 8);

        texts.ShouldContain("Made 2027-04-01 00:00 UTC by Riley Admin");
        texts.ShouldContain("Made for: Annual audit.");
        texts.ShouldContain("Copies: No");
    }

    [Test]
    public void WhatToKnow_PrintsTheSentencesInTheirOrder()
    {
        Texts(Build(), 9).ShouldBe([
            "This file prints what the platform held about this customer on 2027-06-03 03:12 UTC. It was made for Notice of the supervisor of 3 June 2027. The platform keeps no copy of it.",
            "A submission that was decided is printed as it was on the day of the decision. Parties and evidence are printed as they are today.",
            "A verification is the statement of the person who made it. The platform judged no document and compared no name.",
            "A hit is a possible match that a list returned. A match is the decision of a person of the firm, and a decision that a hit is not a match was confirmed by a second person.",
            "Not in this file: the transactions of the customer, which the Customer Transactions Report and the Customer Statement print; the customer's bank accounts and tax details; and the copies of the documents, unless this file is in an archive.",
            "This file is the firm's own record. It does not say that the firm has met a requirement of the law, and the platform does not check it against one."
        ]);
    }

    [Test]
    public void ASectionWithNothingToPrint_SaysNone()
    {
        var record = new DueDiligenceDto(
            null, [], new DueDiligenceRelationshipDto(null, null, null, null, null), [], "None",
            null, null, false, null, null, null, null, null);
        var items = Items(record: record, submissions: [], restrictions: []) with
        {
            Evidence = new CustomerEvidenceDto([], Evidence().Upload),
            Alerts = [],
            Exports = [],
            Reasons = []
        };

        var content = Build(items);

        Texts(content, 3).ShouldBe(["None."]);
        Texts(content, 8).ShouldBe(["None."]);
        Texts(content, 7).First().ShouldBe("None.");
    }

    [Test]
    public void TheFile_HoldsNoFullDocumentNumber_AndSaysThatAnotherCustomerHasTheSameNumber_NotWho()
    {
        var evidence = Evidence();
        var party = evidence.Parties[0];
        var passport = party.Documents[0] with
        {
            SameNumber = new SameNumberDto([new EvidencePersonDto(Guid.NewGuid(), "Other Person")], false)
        };
        var items = Items() with { Evidence = evidence with { Parties = [party with { Documents = [passport, party.Documents[1]] }] } };

        var all = AllText(Build(items));

        all.ShouldContain("The same number is recorded for another customer of the firm");
        all.ShouldNotContain("Other Person");
    }
}
