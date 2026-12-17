using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-reliance R28: the record of a reliance file made.</summary>
public class DueDiligenceFileExportRelianceTests
{
    private static readonly DateTimeOffset At = new(2027, 5, 5, 2, 40, 0, TimeSpan.Zero);

    private static RelianceArrangement Arrangement(RelianceDirection direction = RelianceDirection.Outward)
    {
        var arrangement = RelianceArrangement.Create(
            7, direction, RelianceBasis.ReportingEntity, "Harbour Trustees Limited", "NZ", null, new DateOnly(2027, 4, 1),
            direction == RelianceDirection.Inward ? "Checked." : null, 5, "Morgan Reid", At);
        arrangement.Id = 61;
        return arrangement;
    }

    [Test]
    public void AWholeFile_IsWhole_WithNoArrangementAndNoDay()
    {
        var export = DueDiligenceFileExport.Record(7, 42, 5, "Morgan Reid", At, "Notice.", false, 0, 0);

        export.Form.ShouldBe(DueDiligenceFileForm.Whole);
        export.RelianceArrangementId.ShouldBeNull();
        export.RelianceFirmName.ShouldBeNull();
        export.RequestedOn.ShouldBeNull();
    }

    [Test]
    public void AReliance_File_KeepsTheArrangement_ItsFirmNameAtTheWrite_AndTheDayItWasAskedFor()
    {
        var arrangement = Arrangement();

        var export = DueDiligenceFileExport.RecordReliance(
            7, 42, 5, "Morgan Reid", At, " Harbour asked. ", true, 1, 0, arrangement, new DateOnly(2027, 5, 4));

        export.Form.ShouldBe(DueDiligenceFileForm.Reliance);
        export.RelianceArrangementId.ShouldBe(61);
        export.RelianceFirmName.ShouldBe("Harbour Trustees Limited");
        export.RequestedOn.ShouldBe(new DateOnly(2027, 5, 4));
        export.Reason.ShouldBe("Harbour asked.");
        export.WithCopies.ShouldBeTrue();
        export.CopiesIncluded.ShouldBe(1);
    }

    [Test]
    public void AReliance_File_ForAnInwardArrangement_IsRefused()
    {
        Should.Throw<DomainException>(() => DueDiligenceFileExport.RecordReliance(
            7, 42, 5, "Morgan Reid", At, "Asked.", false, 0, 0, Arrangement(RelianceDirection.Inward), null));
    }
}
