using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-evidence R12: the certification of a copy.</summary>
public class DocumentCertificationTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    [Test]
    public void AllThree_AreStored_Trimmed()
    {
        var certification = DocumentCertification.Create(" Alex Referee ", " Justice of the peace ", new DateOnly(2026, 11, 28), Today);

        certification.CertifierName.ShouldBe("Alex Referee");
        certification.Capacity.ShouldBe("Justice of the peace");
        certification.CertifiedOn.ShouldBe(new DateOnly(2026, 11, 28));
    }

    [Test]
    public void TwoOfThree_AreRefused_AtTheMissingField()
    {
        Fields(DocumentCertification.RefusalsOf(null, "Justice of the peace", Today, Today)).ShouldBe(["CertifierName"]);
        Fields(DocumentCertification.RefusalsOf("Alex Referee", " ", Today, Today)).ShouldBe(["Capacity"]);
        Fields(DocumentCertification.RefusalsOf("Alex Referee", "Justice of the peace", null, Today)).ShouldBe(["CertifiedOn"]);
        Should.Throw<DomainException>(() => DocumentCertification.Create("Alex Referee", null, Today, Today));
    }

    [Test]
    public void TheTexts_AtTheirLimits()
    {
        DocumentCertification.RefusalsOf(new string('n', 200), new string('c', 100), Today, Today).ShouldBeEmpty();
        Fields(DocumentCertification.RefusalsOf(new string('n', 201), new string('c', 101), Today, Today))
            .ShouldBe(["CertifierName", "Capacity"]);
    }

    [Test]
    public void CertifiedOn_FromTheFirstDayOf1900_ToTheDayAfterToday()
    {
        DocumentCertification.RefusalsOf("A", "B", new DateOnly(1900, 1, 1), Today).ShouldBeEmpty();
        DocumentCertification.RefusalsOf("A", "B", Today.AddDays(1), Today).ShouldBeEmpty();
        Fields(DocumentCertification.RefusalsOf("A", "B", Today.AddDays(2), Today)).ShouldBe(["CertifiedOn"]);
        Fields(DocumentCertification.RefusalsOf("A", "B", new DateOnly(1899, 12, 31), Today)).ShouldBe(["CertifiedOn"]);
    }

    private static string[] Fields(IReadOnlyList<DueDiligenceRefusal> refusals) =>
        refusals.Select(refusal => refusal.Field).ToArray();
}
