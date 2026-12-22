namespace MyWealthV2.Domain.Enums;

/// <summary>Fact-finds R9: what a line of the financial situation is. The amount of the first two is for one year; that of
/// the last two is the value or the balance on the stated day.</summary>
public enum FactFindLineKind
{
    Income = 0,
    Spending = 1,
    Asset = 2,
    Debt = 3
}
