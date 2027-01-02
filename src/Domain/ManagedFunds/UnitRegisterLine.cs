namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// One issue or one cancellation of units of a managed fund for one Account (docs/features/fund-units.md R13–R16): the day
/// it takes effect, the kind and the units. Never changed after it is written; a wrong line is put right by a line of the
/// other kind. The dealing of an instruction writes one, with the Transaction that moves the same units
/// (docs/features/fund-dealing.md R19).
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

    /// <summary>Fund-dealing R19: why the units were issued or cancelled.</summary>
    public UnitRegisterLineReason Reason { get; private set; }

    /// <summary>Fund-dealing R19: the instruction that was dealt; none on a line of a compensation.</summary>
    public int? DealingInstructionId { get; private set; }

    /// <summary>Fund-pricing-errors R27: the compensation whose units were issued.</summary>
    public int? PricingErrorCompensationLineId { get; private set; }

    /// <summary>Fund-tax R23: the tax line whose units were cancelled or issued.</summary>
    public int? FundTaxLineId { get; private set; }

    /// <summary>Fund-dealing R19: the Transaction that moved the same units on the account.</summary>
    public int TransactionId { get; private set; }

    /// <summary>The units the line adds to its Account: below 0 for a cancellation.</summary>
    public decimal SignedUnits => Kind == UnitRegisterLineKind.Issue ? Units : -Units;

    /// <summary>R13, R15, R16: units issued to <paramref name="account"/>. <paramref name="settings"/> is the row of
    /// <paramref name="date"/>, <paramref name="latestPricedDay"/> the latest pricing day of the fund that has a unit price
    /// record, <paramref name="accountLines"/> every line of the Account on the register of the fund, and
    /// <paramref name="source"/> what moved the units (fund-dealing R19).</summary>
    public static UnitRegisterLine Issue(
        ManagedFund fund, Account account, DateOnly date, decimal units, UnitPricingSettings settings,
        DateOnly? latestPricedDay, IReadOnlyCollection<UnitRegisterLine> accountLines, UnitRegisterSource source, DateTimeOffset at) =>
        New(UnitRegisterLineKind.Issue, fund, account, date, units, settings, latestPricedDay, accountLines, source, at);

    /// <summary>R13, R15, R16: units of <paramref name="account"/> cancelled; see <see cref="Issue"/>.</summary>
    public static UnitRegisterLine Cancel(
        ManagedFund fund, Account account, DateOnly date, decimal units, UnitPricingSettings settings,
        DateOnly? latestPricedDay, IReadOnlyCollection<UnitRegisterLine> accountLines, UnitRegisterSource source, DateTimeOffset at) =>
        New(UnitRegisterLineKind.Cancellation, fund, account, date, units, settings, latestPricedDay, accountLines, source, at);

    private static UnitRegisterLine New(
        UnitRegisterLineKind kind, ManagedFund fund, Account account, DateOnly date, decimal units, UnitPricingSettings settings,
        DateOnly? latestPricedDay, IReadOnlyCollection<UnitRegisterLine> accountLines, UnitRegisterSource source, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(fund);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(accountLines);
        ArgumentNullException.ThrowIfNull(source);
        fund.EnsureHasUnit();
        if (account.TenantId != fund.TenantId || account.CustodyMode != CustodyMode.Custodial || account.IsFundAccount)
        {
            throw new DomainException("A register line names a Custodial account of a Customer of the fund's tenant.");
        }

        if (accountLines.Any(line => line.ManagedFundId != fund.Id || line.AccountId != account.Id))
        {
            throw new DomainException("A register line is checked against the lines of its own account and fund.");
        }

        if (kind != KindOf(source.Reason) || !NamesItsSource(source) || source.TransactionId <= 0)
        {
            throw new DomainException(
                "An application, a compensation and a tax credit issue units, a redemption and tax cancel them, and the line names what moved them and its transaction.");
        }

        // R13, fund-tax R22, fund-dealing R16: every unit the Account has can go as it is, and so can the units that a redemption
        // asked for, also when the firm has lowered the decimals since.
        var goesAsItIs = kind == UnitRegisterLineKind.Cancellation
                         && (units == source.RequestedUnits || units == accountLines.Sum(line => line.SignedUnits));
        if (units <= 0m || (!goesAsItIs && decimal.Round(units, settings.UnitDecimals) != units))
        {
            throw new DomainException($"Units must be above 0, with at most {settings.UnitDecimals} decimal places.");
        }

        if (date < (latestPricedDay ?? fund.NextDayToPrice))
        {
            throw new DomainException("A register line is not dated before the latest day whose unit price was worked out.");
        }

        var line = new UnitRegisterLine
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            AccountId = account.Id,
            Date = date,
            Kind = kind,
            Units = units,
            RecordedAt = at,
            Reason = source.Reason,
            DealingInstructionId = source.DealingInstructionId,
            PricingErrorCompensationLineId = source.PricingErrorCompensationLineId,
            FundTaxLineId = source.FundTaxLineId,
            TransactionId = source.TransactionId
        };
        if (kind == UnitRegisterLineKind.Cancellation)
        {
            EnsureNeverBelowZero([.. accountLines, line]);
        }

        return line;
    }

    private static UnitRegisterLineKind KindOf(UnitRegisterLineReason reason) =>
        reason is UnitRegisterLineReason.Redemption or UnitRegisterLineReason.Tax ? UnitRegisterLineKind.Cancellation : UnitRegisterLineKind.Issue;

    /// <summary>Fund-dealing R19, fund-pricing-errors R27, fund-tax R23: a compensation line for a compensation, a tax line for tax and
    /// for a tax credit, else an instruction; never two of them.</summary>
    private static bool NamesItsSource(UnitRegisterSource source) => source.Reason switch
    {
        UnitRegisterLineReason.PricingErrorCompensation =>
            source is { PricingErrorCompensationLineId: not null, DealingInstructionId: null, FundTaxLineId: null },
        UnitRegisterLineReason.Tax or UnitRegisterLineReason.TaxCredit =>
            source is { FundTaxLineId: not null, DealingInstructionId: null, PricingErrorCompensationLineId: null },
        _ => source is { DealingInstructionId: not null, PricingErrorCompensationLineId: null, FundTaxLineId: null }
    };

    /// <summary>R15: at the end of every day, not only after the last line.</summary>
    private static void EnsureNeverBelowZero(IEnumerable<UnitRegisterLine> lines)
    {
        var units = 0m;
        foreach (var day in lines.GroupBy(line => line.Date).OrderBy(group => group.Key))
        {
            units += day.Sum(line => line.SignedUnits);
            if (units < 0m)
            {
                throw new DomainException("An account cannot have fewer than 0 units at the end of a day.");
            }
        }
    }
}
