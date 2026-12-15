using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-entities R28, R29: the entity documents, and a verification of an entity, of a structure and of
/// an authority: what it keeps and what it covers.</summary>
public class EntityVerificationTests
{
    private const int Party = 3;
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 1, 33, 0, TimeSpan.Zero);

    private static readonly EntityParticulars Trust = EntityParticulars.Create(
        "Harper Family Trust", "Discretionary family trust", "NZ", "TR-1", new DateOnly(2015, 6, 2),
        Address.Create(["18 Example Road"], "NZ"), "Three trustees.", "The children.", null, Today);

    private static readonly PartyParticulars TheTrust = new(null, Trust, null);

    private static readonly PartyParticulars Robin = new(
        PersonParticulars.Create("Robin", null, "Harper", new DateOnly(1971, 9, 4), null, Today),
        null,
        "Trustee under the deed.");

    [TestCase(IdentityDocumentType.TrustDeed)]
    [TestCase(IdentityDocumentType.RegisterExtract)]
    [TestCase(IdentityDocumentType.Constitution)]
    [TestCase(IdentityDocumentType.OwnershipDocument)]
    [TestCase(IdentityDocumentType.AuthorityDocument)]
    public void AnEntityDocument_IsOfTheGroupEntity_NeedsADescription_AndTakesNoNumber(IdentityDocumentType type)
    {
        IdentityDocument.GroupOf(type).ShouldBe(DocumentGroup.Entity);
        IdentityDocument.RefusalsOf(type, "The deed of 2 June 2015.", null, null, null, null, Today).ShouldBeEmpty();
        IdentityDocument.RefusalsOf(type, null, "NZ", null, null, null, Today).ShouldBe(
            [new DueDiligenceRefusal("Description", IdentityDocument.EntityDescriptionMessage)]);
        IdentityDocument.RefusalsOf(type, "The deed.", null, "123", null, null, Today).ShouldBe(
            [new DueDiligenceRefusal("Number", IdentityDocument.EntityNumberMessage)]);
    }

    [Test]
    public void TheNameAndTheStructureOfAnEntity_KeepItsLegalNameNumberFormCountryDayAndStructure()
    {
        var verification = Record(TheTrust, [VerifiedParticular.Name, VerifiedParticular.Structure], "The deed shows it.");

        verification.Verifies.ShouldBe([VerifiedParticular.Name, VerifiedParticular.Structure]);
        verification.LegalName.ShouldBe("Harper Family Trust");
        verification.RegistrationNumber.ShouldBe("TR-1");
        verification.FamilyName.ShouldBeNull();
        verification.LegalForm.ShouldBe("Discretionary family trust");
        verification.Country.ShouldBe("NZ");
        verification.FormedOn.ShouldBe(new DateOnly(2015, 6, 2));
        verification.Structure.ShouldBe("Three trustees.");
        verification.Covers(VerifiedParticular.Name, TheTrust).ShouldBeTrue();
        verification.Covers(VerifiedParticular.Structure, TheTrust).ShouldBeTrue();
    }

    [Test]
    public void AChangeOfTheStructure_OfOneLetter_EndsTheCover_AndAChangeOfTheNumberEndsThatOfTheName()
    {
        var verification = Record(TheTrust, [VerifiedParticular.Name, VerifiedParticular.Structure], "Seen.");
        var changed = EntityParticulars.Create(
            "Harper Family Trust", "Discretionary family trust", "NZ", "TR-2", new DateOnly(2015, 6, 2),
            Trust.Address, "Three trustees!", "The children.", null, Today);

        verification.Covers(VerifiedParticular.Structure, new PartyParticulars(null, changed, null)).ShouldBeFalse();
        verification.Covers(VerifiedParticular.Name, new PartyParticulars(null, changed, null)).ShouldBeFalse();
        verification.MatchesParticulars(new PartyParticulars(null, changed, null)).ShouldBeFalse();
    }

    [Test]
    public void TheAuthority_KeepsItsText_AndCoversWhileTheTextIsTheSame()
    {
        var verification = Record(Robin, [VerifiedParticular.Name, VerifiedParticular.Authority], "Seen the deed.");

        verification.Authority.ShouldBe("Trustee under the deed.");
        verification.FamilyName.ShouldBe("Harper");
        verification.Covers(VerifiedParticular.Authority, Robin).ShouldBeTrue();
        verification.Covers(VerifiedParticular.Authority, Robin with { Authority = "Attorney." }).ShouldBeFalse();
    }

    [Test]
    public void TheDateOfBirthOfAnEntity_TheStructureOfAPerson_AndAnAuthorityNotHeld_AreRefusedAtVerifies()
    {
        foreach (var (now, verifies) in new (PartyParticulars, VerifiedParticular)[]
                 {
                     (TheTrust, VerifiedParticular.DateOfBirth),
                     (Robin, VerifiedParticular.Structure),
                     (Robin with { Authority = null }, VerifiedParticular.Authority),
                     (new PartyParticulars(null, EntityParticulars.Empty, null), VerifiedParticular.Name),
                     (new PartyParticulars(null, EntityParticulars.Empty, null), VerifiedParticular.Structure)
                 })
        {
            IdentityVerification.EvidenceRefusalsOf(Party, now, [verifies], VerificationMethod.Other, [])
                .ShouldBe([new DueDiligenceRefusal("Verifies", IdentityVerification.VerifiesNotHeldMessage)]);
        }
    }

    [Test]
    public void AStructure_NeedsANote_WhateverTheMethod()
    {
        IdentityVerification.ShapeRefusalsOf(
                [VerifiedParticular.Structure], VerificationMethod.CertifiedCopy, 1, null, null, null, Today, Today)
            .ShouldBe([new DueDiligenceRefusal("Note", IdentityVerification.StructureNoteMessage)]);
    }

    [Test]
    public void Unverified_OfAnEntity_ListsTheNameAndTheStructure_UntilAVerificationCoversThem()
    {
        var asks = new[] { VerifiedParticular.Name, VerifiedParticular.Structure };

        IdentityVerification.Unverified([], TheTrust, asks).ShouldBe(asks);
        IdentityVerification.Unverified([Record(TheTrust, asks, "Seen.")], TheTrust, asks).ShouldBeEmpty();
    }

    private static IdentityVerification Record(PartyParticulars now, VerifiedParticular[] verifies, string note) =>
        IdentityVerification.Record(
            7, Party, 11, now, verifies, VerificationMethod.Other, [], Today, null, null, note, 5, "Alex Adviser", At);
}
