namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-disclosure R6: a section of the disclosure statement of a firm, in the order every read gives them.</summary>
public enum DisclosureSection
{
    /// <summary>The types of financial advice products the firm gives advice about.</summary>
    Products = 0,

    /// <summary>The material limits or restrictions on the nature and scope of the advice.</summary>
    Limits = 1,

    /// <summary>Each reliability event that happened to the firm.</summary>
    Reliability = 2,

    /// <summary>What a Customer will or may pay for the advice and for acting on it.</summary>
    Fees = 3,

    /// <summary>Conflicts of interest, commissions and other incentives.</summary>
    Conflicts = 4,

    /// <summary>How to complain, and the dispute resolution scheme.</summary>
    Complaints = 5,

    /// <summary>The duties that bind the firm and the people who advise for it.</summary>
    Duties = 6
}
