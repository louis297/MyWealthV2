namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-records R7: where an advice record is. It goes from <see cref="InPreparation"/> to <see cref="Given"/> and
/// from there to <see cref="Withdrawn"/>, and never back.</summary>
public enum AdviceRecordStatus
{
    /// <summary>A person writes it, and nothing of it is advice yet.</summary>
    InPreparation = 0,

    /// <summary>A person gave it to the Customer; it is kept as it was.</summary>
    Given = 1,

    /// <summary>A given record that a person of the firm says was recorded by mistake.</summary>
    Withdrawn = 2
}
