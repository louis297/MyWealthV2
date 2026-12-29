namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>A Customer who holds units of a fund, with the units of every Account of that Customer added (docs/features/fund-limits.md
/// R3).</summary>
public sealed record FundInvestor(int CustomerId, decimal Units);

/// <summary>
/// The investors of a managed fund at the end of a day, the one with the most units first (docs/features/fund-limits.md R11, R12, R31).
/// Every comparison with a share is made without rounding.
/// </summary>
public sealed class FundInvestorCount
{
    private FundInvestorCount(decimal unitsOnIssue, IReadOnlyList<FundInvestor> investors) => (UnitsOnIssue, Investors) = (unitsOnIssue, investors);

    public decimal UnitsOnIssue { get; }

    public IReadOnlyList<FundInvestor> Investors { get; }

    public int Count => Investors.Count;

    /// <summary>The share of the units of the largest investor, with 4 decimals; <c>null</c> with no unit on issue.</summary>
    public decimal? LargestPercent => UnitsOnIssue > 0m ? PercentOf(Investors[0]) : null;

    /// <summary>R11: the largest investor holds more than <see cref="PieRequirements.MaximumInvestorInterestPercent"/> of the units.</summary>
    public bool LargestIsAboveMaximum => Count > 0 && Investors[0].Units * 100m > PieRequirements.MaximumInvestorInterestPercent * UnitsOnIssue;

    /// <summary>R12, R31: the investors with <see cref="PieRequirements.AssociateInterestPercent"/> of the units or more.</summary>
    public IReadOnlyList<FundInvestor> Large => [.. Investors.Where(row => row.Units * 100m >= PieRequirements.AssociateInterestPercent * UnitsOnIssue)];

    /// <summary>The share of the units of <paramref name="investor"/>, with 4 decimals.</summary>
    public decimal PercentOf(FundInvestor investor)
    {
        ArgumentNullException.ThrowIfNull(investor);
        return decimal.Round(investor.Units / UnitsOnIssue * 100m, 4, MidpointRounding.AwayFromZero);
    }

    /// <summary>The investors at the end of <paramref name="day"/>. <paramref name="accountCustomers"/> has the Customer of every Account
    /// with a line.</summary>
    public static FundInvestorCount Of(IEnumerable<UnitRegisterLine> lines, IReadOnlyDictionary<int, int> accountCustomers, DateOnly day) =>
        Of(UnitRegister.UnitsOn(lines, day), accountCustomers);

    /// <summary>The investors with the units of each Account at the end of a day.</summary>
    public static FundInvestorCount Of(IReadOnlyDictionary<int, decimal> accountUnits, IReadOnlyDictionary<int, int> accountCustomers)
    {
        ArgumentNullException.ThrowIfNull(accountUnits);
        ArgumentNullException.ThrowIfNull(accountCustomers);
        return new FundInvestorCount(
            accountUnits.Values.Sum(),
            [
                .. accountUnits.GroupBy(row => accountCustomers[row.Key], row => row.Value)
                    .Select(units => new FundInvestor(units.Key, units.Sum()))
                    .Where(row => row.Units > 0m)
                    .OrderByDescending(row => row.Units).ThenBy(row => row.CustomerId)
            ]);
    }
}
