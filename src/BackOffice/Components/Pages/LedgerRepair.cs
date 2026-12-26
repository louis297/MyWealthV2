namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>The scope of a ledger repair: the Tenant, one Account, or one holding (ledger-replay R27).</summary>
public sealed record RepairScope(Guid TenantId, Guid? AccountId = null, Guid? InstrumentId = null);

/// <summary>Back-office-ledger "Repair": which holdings a repair can rebuild, the confirm step and the result, built
/// apart from the page so that a test can call them without a browser.</summary>
public static class LedgerRepair
{
    public const string Failed =
        "The repair did not finish. Accounts repaired before the failure stay repaired. The check below shows what is left; repair again to continue.";

    public const string NothingToRepair = "Nothing to repair.";

    public const string Unbalanced = "A reversed transaction and its reversal do not cancel on this holding. Report it.";

    /// <summary>A holding with a fault is never rebuilt (ledger-replay R9); every other listed holding can be: its cost
    /// differs, or its Holdings row differs from the legs (R12, R13).</summary>
    public static bool CanRebuild(LedgerCheckHolding holding) => holding.Status != "Fault";

    public static IReadOnlyList<LedgerCheckHolding> Candidates(IReadOnlyList<LedgerCheckHolding> listed, RepairScope scope) =>
        listed
            .Where(CanRebuild)
            .Where(holding => scope.AccountId is not { } account || holding.Account.Id == account)
            .Where(holding => scope.InstrumentId is not { } instrument || holding.Instrument.Id == instrument)
            .ToList();

    /// <summary>BO-L11: what the check on the page shows for the scope. The numbers are the holdings that can be rebuilt
    /// and the sum of their <c>differingLegs</c>; at 0 only a Holdings row differs and the cost is not named.</summary>
    public static string Confirm(RepairScope scope, string tenantName, IReadOnlyList<LedgerCheckHolding> listed)
    {
        var candidates = Candidates(listed, scope);
        var legs = candidates.Sum(holding => holding.DifferingLegs);
        string question;
        bool oneRow;
        if (scope.InstrumentId is not null && candidates.Count == 1)
        {
            question = $"Repair {candidates[0].Instrument.Symbol} in {LedgerText.Account(candidates[0].Account)}?";
            oneRow = true;
        }
        else
        {
            var name = scope.AccountId is { } account
                ? candidates.FirstOrDefault(holding => holding.Account.Id == account) is { } named
                    ? LedgerText.Account(named.Account)
                    : account.ToString()
                : tenantName;
            question = $"Repair {Plural(candidates.Count, "holding", "holdings")} of {name}?";
            oneRow = candidates.Count == 1;
        }

        var rows = oneRow ? "the Holdings row is written again" : "the Holdings rows are written again";
        var change = legs == 0
            ? char.ToUpperInvariant(rows[0]) + rows[1..] + "."
            : $"The cost of {Plural(legs, "sale or transfer out", "sales or transfers out")} is restated to the cost of the walk, and {rows}.";
        return $"{question} {change} Every change is recorded. It cannot be undone here.";
    }

    public static string Counts(RepairLedgerResult result) =>
        $"Checked {Plural(result.Checked, "holding", "holdings")}: {result.Rebuilt.Count} rebuilt, {result.NotRebuilt.Count} not rebuilt, {result.Unchanged} unchanged.";

    public static bool IsNothing(RepairLedgerResult result) => result.Rebuilt.Count == 0 && result.NotRebuilt.Count == 0;

    public static string Reason(NotRebuiltHolding holding) => holding.Reason switch
    {
        "Fault" when holding.Fault is { } fault => $"{LedgerText.Fault(fault)} ({LedgerText.Instant(fault.BookedAt)})",
        "Unbalanced" => Unbalanced,
        _ => holding.Reason
    };

    private static string Plural(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count} {many}";
}
