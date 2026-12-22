namespace MyWealthV2.Domain.Enums;

/// <summary>Fact-finds R19: the parts of a fact find that are named as missing, in the order of a read. The investment
/// experience is never one of them.</summary>
public enum FactFindPart
{
    FinancialSituation = 0,
    Needs = 1,
    Goals = 2
}
