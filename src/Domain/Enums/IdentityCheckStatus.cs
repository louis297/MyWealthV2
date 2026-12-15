namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-identity-checks R9: where an identity check stands.</summary>
public enum IdentityCheckStatus
{
    /// <summary>Asked for and not answered.</summary>
    Pending = 0,
    Answered = 1,
    Cancelled = 2
}
