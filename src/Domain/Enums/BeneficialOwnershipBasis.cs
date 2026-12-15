namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-entities R17: why the firm says a person is a beneficial owner of the Customer.</summary>
public enum BeneficialOwnershipBasis
{
    /// <summary>The person owns more than 25 % of the Customer, directly or through others.</summary>
    Ownership = 0,

    /// <summary>The person has effective control of the Customer, directly or through others.</summary>
    Control = 1
}
