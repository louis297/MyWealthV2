namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-screening R24: the list a hit is on. A family member or a close associate of a person who
/// holds or held a prominent public function is of the kind <c>PoliticallyExposedPerson</c>.</summary>
public enum ScreeningHitKind
{
    PoliticallyExposedPerson = 0,
    Sanctions = 1
}
