namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-screening R10 to R13: why a provider screening was asked for.</summary>
public enum ScreeningTrigger
{
    /// <summary>R11: the record was submitted.</summary>
    Submission = 0,

    /// <summary>R13: the repeat of an approved record.</summary>
    Repeat = 1,

    /// <summary>R12: a person asked.</summary>
    Request = 2
}
