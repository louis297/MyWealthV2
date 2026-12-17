using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-reliance R6 to R8: a reliance arrangement and its shape.</summary>
public class RelianceArrangementTests
{
    private static readonly DateTimeOffset At = new(2027, 3, 1, 22, 10, 0, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private const string Note = "Kauri is on the register and keeps identity records for five years.";

    private static RelianceArrangement Inward(
        RelianceBasis basis = RelianceBasis.ReportingEntity, string country = "NZ") =>
        RelianceArrangement.Create(
            7, RelianceDirection.Inward, basis, "Kauri Wealth Limited", country, "FSP000000", Today, Note, 5,
            "Morgan Reid", At);

    private static string[] Fields(
        RelianceDirection direction = RelianceDirection.Inward,
        RelianceBasis basis = RelianceBasis.ReportingEntity,
        string? firmName = "Kauri Wealth Limited",
        string? country = "NZ",
        string? registration = "FSP000000",
        DateOnly? agreedOn = null,
        string? note = Note,
        bool noDay = false) =>
        RelianceArrangement.RefusalsOf(
                direction, basis, firmName, country, registration, noDay ? null : agreedOn ?? Today, note, Today)
            .Select(refusal => refusal.Field)
            .ToArray();

    [Test]
    public void Create_IsInForce_WithTheFieldsTrimmed_TheCountryUpperCase_AndWhoAndWhen()
    {
        var id = Guid.NewGuid();

        var arrangement = RelianceArrangement.Create(
            7, RelianceDirection.Inward, RelianceBasis.ReportingEntity, "  Kauri Wealth Limited ", "nz", " FSP000000 ",
            Today, $"  {Note} ", 5, "Morgan Reid", At, id);

        arrangement.PublicId.ShouldBe(id);
        arrangement.TenantId.ShouldBe(7);
        arrangement.Direction.ShouldBe(RelianceDirection.Inward);
        arrangement.Basis.ShouldBe(RelianceBasis.ReportingEntity);
        arrangement.FirmName.ShouldBe("Kauri Wealth Limited");
        arrangement.Country.ShouldBe("NZ");
        arrangement.Registration.ShouldBe("FSP000000");
        arrangement.AgreedOn.ShouldBe(Today);
        arrangement.Note.ShouldBe(Note);
        arrangement.CreatedByUserId.ShouldBe(5);
        arrangement.CreatedByName.ShouldBe("Morgan Reid");
        arrangement.CreatedAt.ShouldBe(At);
        arrangement.InForce.ShouldBeTrue();
        arrangement.Status.ShouldBe(RelianceArrangementStatus.InForce);
        arrangement.EndedOn.ShouldBeNull();
        arrangement.EndedByUserId.ShouldBeNull();
        arrangement.EndedByName.ShouldBeNull();
        arrangement.EndedAt.ShouldBeNull();
        arrangement.EndNote.ShouldBeNull();
    }

    [Test]
    public void Create_WithoutAPublicId_GetsOne()
    {
        Inward().PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void EachDirection_WithEachBasisItTakes_HasNoRefusal(
        [Values] RelianceDirection direction, [Values] RelianceBasis basis)
    {
        if (direction == RelianceDirection.Outward && basis == RelianceBasis.OverseasEquivalent)
        {
            Fields(direction, basis, country: "AU").ShouldBe(["Basis"]);
            return;
        }

        var country = basis == RelianceBasis.OverseasEquivalent ? "AU" : "NZ";
        Fields(direction, basis, country: country).ShouldBeEmpty();
    }

    [Test]
    public void AnOverseasEquivalent_InNewZealand_IsRefusedAtTheCountry()
    {
        RelianceArrangement.RefusalsOf(
                RelianceDirection.Inward, RelianceBasis.OverseasEquivalent, "Harbour", "NZ", null, Today, Note, Today)
            .ShouldHaveSingleItem()
            .ShouldBe(new(nameof(RelianceArrangement.Country), RelianceArrangement.OverseasNewZealandMessage));
    }

    [Test]
    public void AnOutwardOverseasEquivalent_IsRefusedAtTheBasis()
    {
        RelianceArrangement.RefusalsOf(
                RelianceDirection.Outward, RelianceBasis.OverseasEquivalent, "Harbour", "AU", null, Today, null, Today)
            .ShouldHaveSingleItem()
            .ShouldBe(new(nameof(RelianceArrangement.Basis), RelianceArrangement.OutwardOverseasMessage));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void NoFirmName_IsRefused(string? firmName)
    {
        Fields(firmName: firmName).ShouldBe(["FirmName"]);
    }

    [Test]
    public void AFirmName_At200_IsTaken_And201_IsRefused()
    {
        Fields(firmName: new string('K', 200)).ShouldBeEmpty();
        Fields(firmName: new string('K', 201)).ShouldBe(["FirmName"]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("XX")]
    [TestCase("NZL")]
    public void ACountryThatIsNoCode_IsRefused(string? country)
    {
        Fields(country: country).ShouldBe(["Country"]);
    }

    [Test]
    public void ACountryCode_InLowerCase_IsTaken()
    {
        Fields(country: "au").ShouldBeEmpty();
    }

    [Test]
    public void NoRegistration_IsTaken_AndOneAt100_IsTaken()
    {
        Fields(registration: null).ShouldBeEmpty();
        Fields(registration: new string('1', 100)).ShouldBeEmpty();
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ABlankRegistration_IsRefused(string registration)
    {
        Fields(registration: registration).ShouldBe(["Registration"]);
    }

    [Test]
    public void ARegistration_At101_IsRefused()
    {
        Fields(registration: new string('1', 101)).ShouldBe(["Registration"]);
    }

    [Test]
    public void AgreedOn_From1900_ToTheDayAfterToday_IsTaken()
    {
        Fields(agreedOn: new DateOnly(1900, 1, 1)).ShouldBeEmpty();
        Fields(agreedOn: Today.AddDays(1)).ShouldBeEmpty();
    }

    [Test]
    public void AgreedOn_Before1900_AfterTheDayAfterToday_OrMissing_IsRefused()
    {
        Fields(agreedOn: new DateOnly(1899, 12, 31)).ShouldBe(["AgreedOn"]);
        Fields(agreedOn: Today.AddDays(2)).ShouldBe(["AgreedOn"]);
        Fields(noDay: true).ShouldBe(["AgreedOn"]);
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void AnInwardArrangement_WithNoNote_IsRefused(string? note)
    {
        Fields(note: note).ShouldBe(["Note"]);
    }

    [Test]
    public void AnOutwardArrangement_WithNoNote_IsTaken_ButABlankOne_IsRefused()
    {
        Fields(RelianceDirection.Outward, note: null).ShouldBeEmpty();
        Fields(RelianceDirection.Outward, note: "  ").ShouldBe(["Note"]);
    }

    [Test]
    public void ANote_At2000_IsTaken_And2001_IsRefused()
    {
        Fields(note: new string('n', 2000)).ShouldBeEmpty();
        Fields(note: new string('n', 2001)).ShouldBe(["Note"]);
    }

    [Test]
    public void NoRefusal_NamesTheValueSent()
    {
        var refusals = RelianceArrangement.RefusalsOf(
            RelianceDirection.Inward, RelianceBasis.OverseasEquivalent, new string('Q', 201), "NZ",
            new string('R', 101), new DateOnly(1800, 1, 1), new string('S', 2001), Today);

        refusals.Select(refusal => refusal.Field).Order().ShouldBe(["AgreedOn", "Country", "FirmName", "Note", "Registration"]);
        refusals.ShouldAllBe(refusal => !refusal.Message.Contains("QQ") && !refusal.Message.Contains("RR")
                                        && !refusal.Message.Contains("SS") && !refusal.Message.Contains("1800"));
    }

    [Test]
    public void Create_RefusesWhatTheRefusalsName()
    {
        Should.Throw<DomainException>(() => RelianceArrangement.Create(
                7, RelianceDirection.Inward, RelianceBasis.ReportingEntity, "Kauri", "NZ", null, Today, null, 5,
                "Morgan Reid", At))
            .Message.ShouldBe(RelianceArrangement.NoteMessage);
    }
}
