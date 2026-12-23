namespace MyWealthV2.Domain.Enums;

/// <summary>Goal-projections R23: a projection beside the amount of its goal. It compares two numbers and says nothing about
/// whether the goal will be reached (R43). Stored by number.</summary>
public enum ProjectionComparison
{
    NoAmount = 0,
    OtherCurrency = 1,
    Reaches = 2,
    Short = 3
}
