namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-decision R20: a person who acts on a record, with the name as it is at that moment.</summary>
public sealed record DueDiligenceActor(int UserId, string Name);
