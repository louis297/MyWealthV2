namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-evidence R8: what an identity document is. It does not say which document is enough for
/// what (R6).</summary>
public enum IdentityDocumentType
{
    Passport = 0,

    /// <summary>A certificate of identity, a refugee travel document, an emergency travel document.</summary>
    TravelDocument = 1,

    NationalIdentityCard = 2,

    DriverLicence = 3,

    FirearmsLicence = 4,

    BirthCertificate = 5,

    CitizenshipCertificate = 6,

    /// <summary>A card with a photo that is none of the above, such as a Kiwi Access Card.</summary>
    PhotoCard = 7,

    /// <summary>A card or a statement of a bank. It takes no number (R10).</summary>
    BankDocument = 8,

    /// <summary>A document or a statement of a government agency.</summary>
    GovernmentDocument = 9,

    Other = 10
}
