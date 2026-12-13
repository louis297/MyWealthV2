namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Due-diligence-decision R18: the level of due diligence a firm applied, kept on every approval. <c>Enhanced</c> and
/// <c>Simplified</c> are reserved names that no write accepts; KY5 opens <c>Enhanced</c>.
/// </summary>
public enum DueDiligenceLevel
{
    Standard = 0
}
