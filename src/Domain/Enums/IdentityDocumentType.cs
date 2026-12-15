namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-evidence R8; due-diligence-enhanced R20: what a document is, eleven identity types and seven
/// supporting types. It does not say which document is enough for what (R6).</summary>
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

    Other = 10,

    /// <summary>A statement of an investment, a superannuation or a KiwiSaver account. Supporting.</summary>
    InvestmentStatement = 11,

    /// <summary>A payslip, a confirmation of a salary, a statement of earnings of a tax authority. Supporting.</summary>
    IncomeDocument = 12,

    /// <summary>The financial statements of a business. Supporting.</summary>
    FinancialAccounts = 13,

    /// <summary>An agreement for the sale of a property, a business or shares, or its settlement statement.
    /// Supporting.</summary>
    SaleAgreement = 14,

    /// <summary>A grant of probate, letters of administration, a will. Supporting.</summary>
    EstateDocument = 15,

    /// <summary>A letter of a lawyer, an accountant or another agent of the person. Supporting.</summary>
    ProfessionalLetter = 16,

    /// <summary>A bill or a letter of a utility, a council or a landlord. Supporting.</summary>
    UtilityDocument = 17,

    /// <summary>Due-diligence-entities R28: a trust deed, or a deed of appointment, retirement or variation. Entity.</summary>
    TrustDeed = 18,

    /// <summary>A certificate or an extract of a register of companies or of another public register. Entity.</summary>
    RegisterExtract = 19,

    /// <summary>The constitution of a company, a shareholders' agreement or the like. Entity.</summary>
    Constitution = 20,

    /// <summary>A share register, a structure chart, or a written statement about the owners, the controllers or the
    /// nominees of an entity. Entity.</summary>
    OwnershipDocument = 21,

    /// <summary>A power of attorney, a resolution, an authority to act form or a court order that shows a person's
    /// authority. Entity.</summary>
    AuthorityDocument = 22
}
