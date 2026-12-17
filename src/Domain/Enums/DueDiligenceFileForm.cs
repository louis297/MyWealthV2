namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-reliance R28: the form of a file made of a Customer.</summary>
public enum DueDiligenceFileForm
{
    /// <summary>The due diligence file, whole (due-diligence-file-and-register R14).</summary>
    Whole = 0,

    /// <summary>A reliance file, made for a firm that relies on the Tenant's firm.</summary>
    Reliance = 1
}
