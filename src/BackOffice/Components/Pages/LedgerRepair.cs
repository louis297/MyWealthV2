namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>The scope of a ledger repair: the Tenant, one Account, or one holding (ledger-replay R27).</summary>
public sealed record RepairScope(Guid TenantId, Guid? AccountId = null, Guid? InstrumentId = null);

/// <summary>Back-office-ledger "Repair": which holdings a repair can rebuild, the confirm step and the result, built
/// apart from the page so that a test can call them without a browser.</summary>
public static class LedgerRepair
{
    public const string Failed = "";

    public const string NothingToRepair = "";

    public static bool CanRebuild(LedgerCheckHolding holding) => false;

    public static IReadOnlyList<LedgerCheckHolding> Candidates(IReadOnlyList<LedgerCheckHolding> listed, RepairScope scope) => [];

    public static string Confirm(RepairScope scope, string tenantName, IReadOnlyList<LedgerCheckHolding> listed) => "";

    public static string Counts(RepairLedgerResult result) => "";

    public static bool IsNothing(RepairLedgerResult result) => false;

    public static string Reason(NotRebuiltHolding holding) => "";
}
