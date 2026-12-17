namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-evidence R24: how a person of the firm verified particulars of a party.</summary>
public enum VerificationMethod
{
    /// <summary>The documents were seen with the person present.</summary>
    InPerson = 0,

    /// <summary>The firm received a certified copy of the documents.</summary>
    CertifiedCopy = 1,

    /// <summary>An electronic source or an identity service answered. Typed by a person; the platform calls no
    /// provider.</summary>
    Electronic = 2,

    /// <summary>Anything else, such as an exception the firm's programme allows.</summary>
    Other = 3,

    /// <summary>Due-diligence-reliance R13: another firm did the due diligence, and the firm relies on it under an
    /// inward reliance arrangement in force.</summary>
    Reliance = 4
}
