namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>An Account whose units on the register are not what it holds (docs/features/fund-units.md R18).</summary>
public sealed record UnitRegisterDifference(int AccountId, decimal RegisterUnits, decimal HoldingQuantity)
{
    /// <summary>R19: what the Account holds beyond what the register says.</summary>
    public decimal Difference => HoldingQuantity - RegisterUnits;
}

/// <summary>The units on issue and the register check (docs/features/fund-units.md R14, R18). Reads no store.</summary>
public static class UnitRegister
{
    /// <summary>R14: the units of each Account at the end of <paramref name="day"/>, or over every line without one. An
    /// Account with no line up to then is not in the answer.</summary>
    public static IReadOnlyDictionary<int, decimal> UnitsOn(IEnumerable<UnitRegisterLine> lines, DateOnly? day = null) =>
        lines.Where(line => day is not { } end || line.Date <= end)
            .GroupBy(line => line.AccountId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.SignedUnits));

    /// <summary>R14: the units on issue: the sum over the Accounts.</summary>
    public static decimal OnIssue(IEnumerable<UnitRegisterLine> lines, DateOnly? day = null) =>
        UnitsOn(lines, day).Values.Sum();

    /// <summary>Fund-tax R8: the day of the line that last took the units of one Account from 0 to above 0; none for an Account that
    /// holds none.</summary>
    public static DateOnly? BecameHolderOn(IEnumerable<UnitRegisterLine> lines)
    {
        var units = 0m;
        DateOnly? since = null;
        foreach (var line in lines.OrderBy(line => line.Date).ThenBy(line => line.Id))
        {
            var before = units;
            units += line.SignedUnits;
            since = units <= 0m ? null : before <= 0m ? line.Date : since;
        }

        return since;
    }

    /// <summary>R18: the Accounts, by id, whose units over every line are not the quantity they hold; an Account that is on
    /// one side only counts 0 on the other.</summary>
    public static IReadOnlyList<UnitRegisterDifference> Differences(
        IReadOnlyDictionary<int, decimal> registerUnits, IReadOnlyDictionary<int, decimal> holdingQuantities) =>
        registerUnits.Keys.Union(holdingQuantities.Keys).Order()
            .Select(account => new UnitRegisterDifference(
                account, registerUnits.GetValueOrDefault(account), holdingQuantities.GetValueOrDefault(account)))
            .Where(row => row.Difference != 0m)
            .ToList();
}
