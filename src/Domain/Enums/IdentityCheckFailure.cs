namespace MyWealthV2.Domain.Enums;

/// <summary>Why a send of an identity check failed (docs/features/due-diligence-identity-checks.md R19). Never a
/// message from the provider.</summary>
public enum IdentityCheckFailure
{
    Unreachable = 0,
    Timeout = 1,
    Unauthorized = 2,
    Unavailable = 3,
    BadResponse = 4,

    /// <summary>R20: an answer the platform cannot store. Stored in no part.</summary>
    InvalidAnswer = 5
}
