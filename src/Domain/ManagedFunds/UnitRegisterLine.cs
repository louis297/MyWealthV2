namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// One issue or one cancellation of units of a managed fund for one Account (docs/features/fund-units.md R13–R16): the day
/// it takes effect, the kind and the units. Never changed after it is written; a wrong line is put right by a line of the
/// other kind. No flow writes one yet (R17).
/// </summary>
public class UnitRegisterLine
{
    private UnitRegisterLine()
    {
    }

    public long Id { get; private set; }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public int AccountId { get; private set; }

    /// <summary>The day the line takes effect: its units are on issue at the end of it.</summary>
    public DateOnly Date { get; private set; }

    public UnitRegisterLineKind Kind { get; private set; }

    /// <summary>Above 0 for both kinds.</summary>
    public decimal Units { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>The units the line adds to its Account: below 0 for a cancellation.</summary>
    public decimal SignedUnits => throw new NotImplementedException();

    /// <summary>R13, R15, R16: units issued to <paramref name="account"/>. <paramref name="settings"/> is the row of
    /// <paramref name="date"/>, <paramref name="latestPricedDay"/> the latest pricing day of the fund that has a unit price
    /// record, and <paramref name="accountLines"/> every line of the Account on the register of the fund.</summary>
    public static UnitRegisterLine Issue(
        ManagedFund fund, Account account, DateOnly date, decimal units, UnitPricingSettings settings,
        DateOnly? latestPricedDay, IReadOnlyCollection<UnitRegisterLine> accountLines, DateTimeOffset at) =>
        throw new NotImplementedException();

    /// <summary>R13, R15, R16: units of <paramref name="account"/> cancelled; see <see cref="Issue"/>.</summary>
    public static UnitRegisterLine Cancel(
        ManagedFund fund, Account account, DateOnly date, decimal units, UnitPricingSettings settings,
        DateOnly? latestPricedDay, IReadOnlyCollection<UnitRegisterLine> accountLines, DateTimeOffset at) =>
        throw new NotImplementedException();
}
