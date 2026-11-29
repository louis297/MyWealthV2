namespace MyWealthV2.Domain.Enums;

/// <summary>What caused a ledger replay (ledger-replay R26). Roadmap LR3 and LR4 add their own causes.</summary>
public enum LedgerReplayCause
{
    /// <summary>A ledger repair by a person (R27).</summary>
    Repair = 0
}
