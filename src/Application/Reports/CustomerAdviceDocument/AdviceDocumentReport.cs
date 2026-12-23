namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>Builds the content of an advice document from what was read (advice-document R19 to R29).</summary>
public static class AdviceDocumentReport
{
    public static AdviceDocumentContent Build(AdviceDocumentSources sources, DateTimeOffset generatedAt) =>
        new([], "", "", [], [], "", "");
}
