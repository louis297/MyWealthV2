using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.DueDiligence.File;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.DueDiligence.DueDiligenceFileFixture;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-reliance R30: what sections 3, 5 and 8 of a due diligence file print of reliance.</summary>
public class DueDiligenceFileRelianceTests
{
    private static readonly Guid RelianceVerificationId = Guid.Parse("c0c0c0c0-0000-4000-8000-0000000000a1");
    private static readonly Guid ArrangementId = Guid.Parse("c0c0c0c0-0000-4000-8000-0000000000a2");
    private static readonly Guid OutwardId = Guid.Parse("c0c0c0c0-0000-4000-8000-0000000000a3");

    private static DueDiligenceFileItems ItemsWithReliance()
    {
        var items = Items();
        var party = items.Evidence.Parties.Single();
        var reliance = new IdentityVerificationDto(
            RelianceVerificationId, "Reliance", ["Address"],
            new VerifiedParticularsDto(null, null, null, null, Address, null, null),
            true, [DocumentId], new DateOnly(2027, 3, 2), null, "KW-004417", null,
            TaylorEvidence, new DateTimeOffset(2027, 3, 2, 1, 0, 0, TimeSpan.Zero), null)
        {
            Reliance = new VerificationRelianceDto(new RelianceArrangementRefDto(ArrangementId, "Kauri Wealth Limited", "ReportingEntity", new DateOnly(2027, 9, 30)))
            {
                Records = new RelianceRecordsDto(
                    "Received", new DateOnly(2027, 3, 10), TaylorEvidence, new DateOnly(2027, 3, 12), TaylorEvidence,
                    "The passport Kauri saw.", [DocumentId])
            }
        };
        var reason = new ReviewReasonDto(
            Guid.Parse("c0c0c0c0-0000-4000-8000-0000000000a4"), "RelianceEnded", "Open", new DateTimeOffset(2027, 10, 1, 0, 0, 0, TimeSpan.Zero),
            null, null, 2, new RelianceEndedDetailDto(RelianceVerificationId, ArrangementId), null, null);
        var export = new DueDiligenceFileExportDto(
            Guid.NewGuid(), new FileExportPersonDto(Riley.Id, Riley.Name), new DateTimeOffset(2027, 5, 5, 2, 40, 0, TimeSpan.Zero),
            "Harbour asked.", false, 0, 0)
        {
            Form = "Reliance",
            Arrangement = new FileExportArrangementDto(OutwardId, "Harbour Trustees Limited"),
            RequestedOn = new DateOnly(2027, 5, 4)
        };
        return items with
        {
            Evidence = items.Evidence with { Parties = [party with { Verifications = [.. party.Verifications, reliance] }] },
            Reasons = [.. items.Reasons, reason],
            Exports = [.. items.Exports, export]
        };
    }

    [Test]
    public void AVerificationByReliance_PrintsTheFirmItKept_TheBasis_TheEnd_AndItsRecords()
    {
        var texts = Texts(Build(ItemsWithReliance()), 3);

        texts.ShouldContain("V2, Reliance");
        texts.ShouldContain("By reliance on: Kauri Wealth Limited, ReportingEntity, the arrangement ended on 2027-09-30");
        texts.ShouldContain("Verification records: Received");
        texts.ShouldContain("Records requested: 2027-03-10, recorded by Taylor Admin");
        texts.ShouldContain("Records received: 2027-03-12, recorded by Taylor Admin: The passport Kauri saw.");
        texts.ShouldContain("Came with the records: Passport");
    }

    [Test]
    public void AVerificationOfAnotherMethod_PrintsNoReliance()
    {
        Texts(Build(), 3).ShouldNotContain(text => text.StartsWith("By reliance on", StringComparison.Ordinal));
    }

    [Test]
    public void AReasonRelianceEnded_IsPrintedAsEveryKind()
    {
        Texts(Build(ItemsWithReliance()), 5)
            .ShouldContain(text => text.Contains("The arrangement of verification V2 ended and its records never came", StringComparison.Ordinal));
    }

    [Test]
    public void FilesMadeBefore_PrintTheFormOfEachRow_AndForAReliance_FileTheFirmAndTheDayItAsked()
    {
        var texts = Texts(Build(ItemsWithReliance()), 8);

        texts.ShouldContain("Form: Whole");
        texts.ShouldContain("Form: Reliance file for Harbour Trustees Limited, asked on 2027-05-04");
    }
}
