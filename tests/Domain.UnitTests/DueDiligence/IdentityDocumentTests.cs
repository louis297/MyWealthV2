using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-evidence R8 to R15, R19; due-diligence-enhanced R20, R21: a document, its copies and its
/// removal.</summary>
public class IdentityDocumentTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 1, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Expiry = new(2032, 5, 4);

    [TestCase(IdentityDocumentType.Passport)]
    [TestCase(IdentityDocumentType.TravelDocument)]
    [TestCase(IdentityDocumentType.NationalIdentityCard)]
    [TestCase(IdentityDocumentType.DriverLicence)]
    [TestCase(IdentityDocumentType.FirearmsLicence)]
    public void ATypeThatNeedsANumber_RefusesNone(IdentityDocumentType type)
    {
        Fields(Refusals(type, number: null)).ShouldContain("Number");
    }

    [TestCase(IdentityDocumentType.BirthCertificate)]
    [TestCase(IdentityDocumentType.CitizenshipCertificate)]
    [TestCase(IdentityDocumentType.PhotoCard)]
    [TestCase(IdentityDocumentType.GovernmentDocument)]
    public void ATypeWithAnOptionalNumberAndExpiry_TakesNeither(IdentityDocumentType type)
    {
        Refusals(type, number: null, expiry: null).ShouldBeEmpty();
    }

    [Test]
    public void ANationalIdentityCard_NeedsNoExpiryDate()
    {
        Refusals(IdentityDocumentType.NationalIdentityCard, expiry: null).ShouldBeEmpty();
    }

    [TestCase(IdentityDocumentType.Passport)]
    [TestCase(IdentityDocumentType.TravelDocument)]
    [TestCase(IdentityDocumentType.DriverLicence)]
    [TestCase(IdentityDocumentType.FirearmsLicence)]
    public void ATypeThatNeedsAnExpiryDate_RefusesNone(IdentityDocumentType type)
    {
        var refusals = Refusals(type, expiry: null);

        Fields(refusals).ShouldBe(["ExpiryDate"]);
        refusals[0].Message.ShouldBe(IdentityDocument.ExpiryDateRequiredMessage);
    }

    [Test]
    public void ABankDocument_TakesNoNumber()
    {
        var refusals = Refusals(IdentityDocumentType.BankDocument, number: "4111111111111111", expiry: null);

        Fields(refusals).ShouldBe(["Number"]);
        refusals[0].Message.ShouldBe("A bank document takes no number.");
        Refusals(IdentityDocumentType.BankDocument, number: null, expiry: null).ShouldBeEmpty();
    }

    [Test]
    public void Other_NeedsADescription_AndMayHaveNoCountry()
    {
        Fields(Refusals(IdentityDocumentType.Other, description: null, country: null, number: null, expiry: null))
            .ShouldBe(["Description"]);
        Refusals(IdentityDocumentType.Other, description: "A United Nations laissez-passer", country: null, number: null,
            expiry: null).ShouldBeEmpty();
    }

    [Test]
    public void EveryTypeButOther_NeedsACountry_FromTheList()
    {
        Fields(Refusals(IdentityDocumentType.Passport, country: null)).ShouldBe(["IssuingCountry"]);
        Fields(Refusals(IdentityDocumentType.Passport, country: "XX")).ShouldBe(["IssuingCountry"]);
        Refusals(IdentityDocumentType.Passport, country: "nz").ShouldBeEmpty();
    }

    private static readonly IdentityDocumentType[] SupportingTypes =
    [
        IdentityDocumentType.InvestmentStatement,
        IdentityDocumentType.IncomeDocument,
        IdentityDocumentType.FinancialAccounts,
        IdentityDocumentType.SaleAgreement,
        IdentityDocumentType.EstateDocument,
        IdentityDocumentType.ProfessionalLetter,
        IdentityDocumentType.UtilityDocument
    ];

    [TestCaseSource(nameof(SupportingTypes))]
    public void ASupportingDocument_WithADescription_TakesNoCountryNoDatesAndNoExpiry(IdentityDocumentType type)
    {
        Refusals(type, description: "Statement of April 2026", country: null, number: null, expiry: null).ShouldBeEmpty();
        Refusals(type, description: "Statement of April 2026", country: "AU", number: null, issueDate: new DateOnly(2026, 4, 30),
            expiry: null).ShouldBeEmpty();
    }

    [TestCaseSource(nameof(SupportingTypes))]
    public void ASupportingDocument_NeedsADescription(IdentityDocumentType type)
    {
        var refusals = Refusals(type, description: " ", country: null, number: null, expiry: null);

        Fields(refusals).ShouldBe(["Description"]);
        refusals[0].Message.ShouldBe("Description is required for a supporting document.");
    }

    [TestCaseSource(nameof(SupportingTypes))]
    public void ASupportingDocument_TakesNoNumber(IdentityDocumentType type)
    {
        var refusals = Refusals(type, description: "Payslip of November 2026", country: null, number: "ACC-123", expiry: null);

        Fields(refusals).ShouldBe(["Number"]);
        refusals[0].Message.ShouldBe("A supporting document takes no number.");
    }

    [Test]
    public void TheGroup_IsIdentityForTheElevenTypesOfKy2_SupportingForTheSeven_AndEntityForTheFive()
    {
        Enum.GetValues<IdentityDocumentType>().Length.ShouldBe(23);
        foreach (var type in Enum.GetValues<IdentityDocumentType>())
        {
            IdentityDocument.GroupOf(type).ShouldBe(
                type >= IdentityDocumentType.TrustDeed ? DocumentGroup.Entity
                : SupportingTypes.Contains(type) ? DocumentGroup.Supporting : DocumentGroup.Identity,
                type.ToString());
        }

        IdentityDocument.Record(7, 3, IdentityDocumentType.SaleAgreement, "Agreement for the sale of shares", "AU", null,
            new DateOnly(2026, 3, 3), null, null, 5, At).Group.ShouldBe(DocumentGroup.Supporting);
        Passport("LM654321").Group.ShouldBe(DocumentGroup.Identity);
    }

    [Test]
    public void ADescription_IsAtMost200Characters()
    {
        Refusals(IdentityDocumentType.Passport, description: new string('d', 200)).ShouldBeEmpty();
        Fields(Refusals(IdentityDocumentType.Passport, description: new string('d', 201))).ShouldBe(["Description"]);
    }

    [Test]
    public void ANumber_IsAtMost50Characters_AndTheMessageHoldsNoValue()
    {
        Refusals(IdentityDocumentType.Passport, number: new string('7', 50)).ShouldBeEmpty();

        var refusals = Refusals(IdentityDocumentType.Passport, number: new string('7', 51));

        Fields(refusals).ShouldBe(["Number"]);
        refusals[0].Message.ShouldNotContain("777");
    }

    [Test]
    public void TheDates_AtEachBound()
    {
        Refusals(IdentityDocumentType.Passport, issueDate: new DateOnly(1900, 1, 1), expiry: "2200-12-31")
            .ShouldBeEmpty();
        Refusals(IdentityDocumentType.Passport, issueDate: Today.AddDays(1)).ShouldBeEmpty();
        Fields(Refusals(IdentityDocumentType.Passport, issueDate: Today.AddDays(2))).ShouldBe(["IssueDate"]);
        Fields(Refusals(IdentityDocumentType.Passport, issueDate: new DateOnly(1899, 12, 31))).ShouldBe(["IssueDate"]);
        Fields(Refusals(IdentityDocumentType.Passport, expiry: "2201-01-01")).ShouldBe(["ExpiryDate"]);
        Fields(Refusals(IdentityDocumentType.Passport, expiry: "1899-12-31")).ShouldBe(["ExpiryDate"]);
    }

    [Test]
    public void AnExpiryDateBeforeTheIssueDate_IsRefused_AndOnTheSameDay_IsNot()
    {
        var issued = new DateOnly(2022, 5, 4);

        Fields(Refusals(IdentityDocumentType.Passport, issueDate: issued, expiry: "2022-05-03"))
            .ShouldBe(["ExpiryDate"]);
        Refusals(IdentityDocumentType.Passport, issueDate: issued, expiry: "2022-05-04").ShouldBeEmpty();
    }

    [Test]
    public void Record_TrimsTheTexts_UpperCasesTheCountry_AndNormalisesTheNumber()
    {
        var certification = DocumentCertification.Create(" Alex Referee ", " Justice of the peace ", Today, Today);

        var document = IdentityDocument.Record(
            7, 3, IdentityDocumentType.DriverLicence, "  A licence  ", " nz ", " dx 12-3456 ", new DateOnly(2021, 9, 10),
            new DateOnly(2031, 9, 10), certification, 5, At);

        document.TenantId.ShouldBe(7);
        document.PartyId.ShouldBe(3);
        document.PublicId.ShouldNotBe(Guid.Empty);
        document.Description.ShouldBe("A licence");
        document.IssuingCountry.ShouldBe("NZ");
        document.Number.ShouldBe("dx 12-3456");
        document.NumberNormalized.ShouldBe("DX123456");
        document.Certification.ShouldBe(certification);
        document.CertifierName.ShouldBe("Alex Referee");
        document.RecordedByUserId.ShouldBe(5);
        document.RecordedAt.ShouldBe(At);
        document.IsRemoved.ShouldBeFalse();
    }

    [Test]
    public void Record_RefusesWhatRefusalsOfRefuses()
    {
        Should.Throw<DomainException>(() => IdentityDocument.Record(
            7, 3, IdentityDocumentType.Passport, null, "NZ", null, null, Expiry, null, 5, At));
    }

    [TestCase("1234", "****")]
    [TestCase("12345", "****2345")]
    [TestCase("LM6543219876", "****9876")]
    [TestCase("LM 65-43 21", "****4321")]
    public void TheMask_KeepsTheLastFourLettersOrDigits(string number, string masked)
    {
        Passport(number).MaskedNumber().ShouldBe(masked);
    }

    [Test]
    public void Expired_IsTrueOnlyBeforeToday_AndNullWithoutAnExpiryDate()
    {
        var document = Passport("LM654321");

        document.IsExpired(Expiry.AddDays(-1)).ShouldBe(false);
        document.IsExpired(Expiry).ShouldBe(false);
        document.IsExpired(Expiry.AddDays(1)).ShouldBe(true);
        IdentityDocument.Record(7, 3, IdentityDocumentType.BirthCertificate, null, "NZ", null, null, null, null, 5, At)
            .IsExpired(Today).ShouldBeNull();
    }

    [Test]
    public void AnEleventhCopy_IsRefused()
    {
        var document = Passport("LM654321");
        for (var i = 0; i < IdentityDocument.MaxFiles; i++)
        {
            AddCopy(document);
        }

        Should.Throw<DomainException>(() => AddCopy(document)).Message.ShouldBe("A document holds at most 10 copies.");
    }

    [Test]
    public void ARemovedCopy_DoesNotCountTowardsTheTen()
    {
        var document = Passport("LM654321");
        var first = AddCopy(document);
        for (var i = 1; i < IdentityDocument.MaxFiles; i++)
        {
            AddCopy(document);
        }

        document.RemoveFile(first.PublicId, inEvidence: false, 5, At);

        AddCopy(document);
        document.Copies.Count.ShouldBe(IdentityDocument.MaxFiles);
    }

    [Test]
    public void Remove_ClearsEveryValue_AndRemovesEachCopy()
    {
        var certification = DocumentCertification.Create("Alex Referee", "Justice of the peace", Today, Today);
        var document = IdentityDocument.Record(
            7, 3, IdentityDocumentType.Passport, "Photo page", "NZ", "LM654321", new DateOnly(2022, 5, 4), Expiry,
            certification, 5, At);
        AddCopy(document);
        AddCopy(document);

        document.Remove(inEvidence: false, 6, At.AddDays(1));

        document.IsRemoved.ShouldBeTrue();
        document.RemovedByUserId.ShouldBe(6);
        document.RemovedAt.ShouldBe(At.AddDays(1));
        document.Type.ShouldBe(IdentityDocumentType.Passport);
        document.Number.ShouldBeNull();
        document.NumberNormalized.ShouldBeNull();
        document.Description.ShouldBeNull();
        document.IssueDate.ShouldBeNull();
        document.ExpiryDate.ShouldBeNull();
        document.Certification.ShouldBeNull();
        document.Files.ShouldAllBe(file => file.IsRemoved && file.RemovedByUserId == 6);
        document.Copies.ShouldBeEmpty();
    }

    [Test]
    public void NothingIsRemoved_WhileAVerificationRestsOnIt()
    {
        var document = Passport("LM654321");
        var copy = AddCopy(document);

        Should.Throw<DomainException>(() => document.Remove(inEvidence: true, 6, At));
        Should.Throw<DomainException>(() => document.RemoveFile(copy.PublicId, inEvidence: true, 6, At));

        document.IsRemoved.ShouldBeFalse();
        document.Number.ShouldBe("LM654321");
        copy.IsRemoved.ShouldBeFalse();
    }

    [Test]
    public void ASecondRemoval_IsRefused()
    {
        var document = Passport("LM654321");
        document.Remove(inEvidence: false, 6, At);

        Should.Throw<DomainException>(() => document.Remove(inEvidence: false, 6, At));
    }

    private static IdentityDocument Passport(string number) =>
        IdentityDocument.Record(7, 3, IdentityDocumentType.Passport, null, "NZ", number, null, Expiry, null, 5, At);

    private static IdentityDocumentFile AddCopy(IdentityDocument document)
    {
        var id = Guid.NewGuid();
        return document.AddFile(id, IdentityDocumentFile.Jpeg, 10, new byte[32], $"{Guid.NewGuid():D}/{id:D}", 5, At);
    }

    private static IReadOnlyList<DueDiligenceRefusal> Refusals(
        IdentityDocumentType type,
        string? description = null,
        string? country = "NZ",
        string? number = "LM654321",
        DateOnly? issueDate = null,
        string? expiry = "2032-05-04") =>
        IdentityDocument.RefusalsOf(type, description, country, number, issueDate,
            expiry is null ? null : DateOnly.Parse(expiry, System.Globalization.CultureInfo.InvariantCulture), Today);

    private static string[] Fields(IReadOnlyList<DueDiligenceRefusal> refusals) =>
        refusals.Select(refusal => refusal.Field).ToArray();
}
