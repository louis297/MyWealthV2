namespace MyWealthV2.Domain.Enums;

/// <summary>Risk-profiles R10: what the answers of a question count for. An answer of a tolerance question has a score; an
/// answer of a capacity question may set a ceiling.</summary>
public enum RiskQuestionKind
{
    Tolerance = 0,
    Capacity = 1
}
