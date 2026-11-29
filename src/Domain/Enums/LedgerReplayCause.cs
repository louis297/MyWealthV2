namespace MyWealthV2.Domain.Enums;

/// <summary>What caused a ledger replay (ledger-replay R26, backdated-entries R28).</summary>
public enum LedgerReplayCause
{
    /// <summary>A ledger repair by a person (ledger-replay R27).</summary>
    Repair = 0,

    /// <summary>A hand entry on an External account (backdated-entries R21), or a flow's Transaction booked on its
    /// outside date on a Custodial account, with no person (outside-date-booking R23).</summary>
    Entry = 1,

    /// <summary>A reverse of a Transaction with a security leg, by hand or by a flow (backdated-entries R25,
    /// reverse-in-any-order R20).</summary>
    Reversal = 2
}
