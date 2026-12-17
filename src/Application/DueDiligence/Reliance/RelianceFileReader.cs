using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>
/// Due-diligence-reliance R25, R26: the content of a reliance file. It asks the reader of the record, of the submissions
/// and of the evidence, and takes from them only what <see cref="RelianceFileContent"/> holds.
/// </summary>
public sealed class RelianceFileReader
{
    /// <summary>R25: the content of the approved submission <paramref name="approved"/>, the evidence it rests on and the
    /// documents those verifications rest on, and nothing else.</summary>
    public static RelianceFileContent Project(
        string tenantName,
        FirmDetails firmDetails,
        Guid customerId,
        string holderKind,
        DateOnly firstApprovedOn,
        DueDiligenceSubmissionItemDto approved,
        CustomerEvidenceDto evidence) =>
        throw new NotImplementedException();
}
