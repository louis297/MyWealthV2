using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>Advice-document R6, R9, R10, §7: whether an advice record gets a document. The handler of a give, the route that has
/// one made and the check before a retry ask here, so that the three never disagree.</summary>
public static class AdviceDocumentRule
{
    public const string NotGivenMessage = "The advice record is not given.";

    public const string WithdrawnMessage = "The advice record was withdrawn.";

    public const string ExistsMessage = "The document of this advice record exists or is being made.";

    /// <summary>Why a record of <paramref name="status"/> gets no document now, or null when it gets one. Its newest document has
    /// <paramref name="documentStatus"/>, null for none. A replaced record is a given one (R13), and a document that failed is no
    /// document (R9).</summary>
    public static string? Refusal(AdviceRecordStatus status, string? documentStatus) => status switch
    {
        AdviceRecordStatus.InPreparation => NotGivenMessage,
        AdviceRecordStatus.Withdrawn => WithdrawnMessage,
        _ => documentStatus is null or "Failed" ? null : ExistsMessage
    };
}
