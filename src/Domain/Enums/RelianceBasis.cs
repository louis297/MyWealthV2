namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-reliance R7: in what capacity the firm that does the due diligence does it, as the firm says.
/// The platform reads it nowhere but on a page and in a document. Fixed at the create.</summary>
public enum RelianceBasis
{
    /// <summary>As a reporting entity under the Act (section 33(2)(a)(i)).</summary>
    ReportingEntity = 0,

    /// <summary>As a person resident in another country who is supervised or regulated for AML/CFT purposes (section
    /// 33(2)(a)(ii)). Inward only, and with a country other than NZ.</summary>
    OverseasEquivalent = 1,

    /// <summary>As a member of the same designated business group (section 32).</summary>
    BusinessGroupMember = 2,

    /// <summary>As an agent that the relying firm authorised (section 34).</summary>
    Agent = 3
}
