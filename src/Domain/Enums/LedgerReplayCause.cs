namespace MyWealthV2.Domain.Enums;

/// <summary>What caused a ledger replay (ledger-replay R26, backdated-entries R28).</summary>
public enum LedgerReplayCause
{
    /// <summary>A ledger repair by a person (ledger-replay R27).</summary>
    Repair = 0,

    /// <summary>A hand entry on an External account (backdated-entries R21).</summary>
    Entry = 1,

    /// <summary>A hand reverse on an External account (backdated-entries R25).</summary>
    Reversal = 2
}
