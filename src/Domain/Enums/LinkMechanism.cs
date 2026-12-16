namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-identity-checks R27: what binds the person the firm deals with to the identity an electronic
/// verification verified.</summary>
public enum LinkMechanism
{
    /// <summary>The person's face was compared with the photograph of their document, with a test that a live person
    /// was present, outside the platform.</summary>
    Biometric = 0,

    /// <summary>The first payment into the Customer's account comes from a bank account in the person's name.</summary>
    FirstPayment = 1,

    /// <summary>The person visits the firm and shows the original document.</summary>
    InPersonVisit = 2,

    /// <summary>Anything else the firm's programme names.</summary>
    Other = 3
}
