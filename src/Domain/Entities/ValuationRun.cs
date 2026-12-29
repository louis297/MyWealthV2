using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// One execution of the valuation work for one Tenant and one through date (valuation-run R13): the trigger, the
/// person (none for the daily job), start and end, and the counts. Each stored valuation names the run that stored
/// it. It never changes after it ends.
/// </summary>
public class ValuationRun : BaseAuditableEntity
{
    private ValuationRun()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public DateOnly ThroughDate { get; private set; }

    public ValuationRunTrigger Trigger { get; private set; }

    public int? RanByUserId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int AccountsProcessed { get; private set; }

    public int AccountsFailed { get; private set; }

    public int DaysValued { get; private set; }

    public int DaysIncomplete { get; private set; }

    /// <summary>The managed funds that had at least one day to value, a failed or a waiting one included (fund-valuation
    /// R22).</summary>
    public int FundsProcessed { get; private set; }

    public int FundsFailed { get; private set; }

    /// <summary>The managed funds that stopped at a day for which an account has no stored valuation (fund-valuation
    /// R16), or because the price of the day before is held (fund-units R35).</summary>
    public int FundsWaiting { get; private set; }

    public int FundDaysValued { get; private set; }

    public int FundDaysIncomplete { get; private set; }

    /// <summary>The Accounts that stopped at a day because they hold a unit whose price of that day is not settled (fund-units
    /// R36).</summary>
    public int AccountsWaiting { get; private set; }

    /// <summary>The unit prices the run worked out and published (fund-units R37).</summary>
    public int UnitPricesPublished { get; private set; }

    /// <summary>The unit prices the run worked out and held back (fund-units R37).</summary>
    public int UnitPricesHeld { get; private set; }

    /// <summary>Fund-dealing R22: the applications and redemptions that the run dealt.</summary>
    public int InstructionsDealt { get; private set; }

    /// <summary>Fund-dealing R17, R22: those that it rejected.</summary>
    public int InstructionsRejected { get; private set; }

    /// <summary>Fund-charges R24: the payments of a management fee that the run stored.</summary>
    public int FundChargePayments { get; private set; }

    /// <summary>Fund-pricing-errors R31: the pricing errors that the run applied.</summary>
    public int PricingErrorsApplied { get; private set; }

    /// <summary>Fund-income R26: the fund incomes that the run stored.</summary>
    public int FundIncomeDays { get; private set; }

    /// <summary>Of those, the ones that are not complete.</summary>
    public int FundIncomeDaysIncomplete { get; private set; }

    /// <summary>Fund-income R21, R26: the managed funds whose income stopped at an Instrument that nobody has classified.</summary>
    public int FundsIncomeWaiting { get; private set; }

    /// <summary>Fund-tax R26: the days of income that the run attributed to unit holders.</summary>
    public int FundAttributionDays { get; private set; }

    /// <summary>Fund-tax R26: the fund tax quarters that the run worked out.</summary>
    public int FundTaxQuartersWorkedOut { get; private set; }

    /// <summary>Of those, the ones that are held (fund-tax R18).</summary>
    public int FundTaxQuartersHeld { get; private set; }

    /// <summary>Fund-tax R26: the unit holder tax lines that the run applied.</summary>
    public int FundTaxLinesApplied { get; private set; }

    /// <summary>Fund-limits R13: the fund limit checks that the run stored.</summary>
    public int FundLimitChecks { get; private set; }

    /// <summary>Fund-limits R13: the limit breaches that those checks opened.</summary>
    public int FundLimitBreachesOpened { get; private set; }

    /// <summary>Fund-limits R13: the limit breaches that those checks ended.</summary>
    public int FundLimitBreachesEnded { get; private set; }

    public static ValuationRun Start(
        int tenantId,
        DateOnly throughDate,
        ValuationRunTrigger trigger,
        int? ranByUserId,
        DateTimeOffset startedAt,
        Guid? publicId = null)
    {
        if (!Enum.IsDefined(trigger))
        {
            throw new DomainException("Unknown valuation run trigger.");
        }

        if ((trigger == ValuationRunTrigger.Scheduled) != (ranByUserId is null))
        {
            throw new DomainException("A scheduled run has no person; a manual run names the person who started it.");
        }

        return new ValuationRun
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            ThroughDate = throughDate,
            Trigger = trigger,
            RanByUserId = ranByUserId,
            StartedAt = startedAt
        };
    }

    /// <summary>R13, fund-valuation R22, fund-units R37, fund-dealing R22, fund-income R26 and fund-tax R26: the run ended with these counts; once.</summary>
    public void Complete(ValuationRunCounts counts, DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(counts);
        if (CompletedAt is not null)
        {
            throw new DomainException("A valuation run ends once.");
        }

        if (counts.AccountsProcessed < 0 || counts.AccountsFailed < 0 || counts.DaysValued < 0 || counts.DaysIncomplete < 0
            || counts.AccountsFailed > counts.AccountsProcessed || counts.DaysIncomplete > counts.DaysValued
            || counts.FundsProcessed < 0 || counts.FundsFailed < 0 || counts.FundsWaiting < 0
            || counts.FundDaysValued < 0 || counts.FundDaysIncomplete < 0
            || counts.FundsFailed + counts.FundsWaiting > counts.FundsProcessed || counts.FundDaysIncomplete > counts.FundDaysValued
            || counts.AccountsWaiting < 0 || counts.AccountsFailed + counts.AccountsWaiting > counts.AccountsProcessed
            || counts.UnitPricesPublished < 0 || counts.UnitPricesHeld < 0
            || counts.UnitPricesPublished + counts.UnitPricesHeld > counts.FundDaysValued
            || counts.InstructionsDealt < 0 || counts.InstructionsRejected < 0
            || (counts.FundsProcessed == 0 && counts.InstructionsDealt + counts.InstructionsRejected > 0)
            || counts.FundChargePayments < 0
            || counts.PricingErrorsApplied < 0 || (counts.FundsProcessed == 0 && counts.PricingErrorsApplied > 0)
            || counts.FundIncomeDays < 0 || counts.FundIncomeDaysIncomplete < 0 || counts.FundIncomeDaysIncomplete > counts.FundIncomeDays
            || counts.FundsIncomeWaiting < 0
            || counts.FundAttributionDays < 0 || counts.FundTaxQuartersWorkedOut < 0 || counts.FundTaxQuartersHeld < 0
            || counts.FundTaxQuartersHeld > counts.FundTaxQuartersWorkedOut || counts.FundTaxLinesApplied < 0
            || counts.FundLimitChecks < 0 || counts.FundLimitBreachesOpened < 0 || counts.FundLimitBreachesEnded < 0)
        {
            throw new DomainException("The counts of a valuation run are not valid.");
        }

        AccountsProcessed = counts.AccountsProcessed;
        AccountsFailed = counts.AccountsFailed;
        DaysValued = counts.DaysValued;
        DaysIncomplete = counts.DaysIncomplete;
        FundsProcessed = counts.FundsProcessed;
        FundsFailed = counts.FundsFailed;
        FundsWaiting = counts.FundsWaiting;
        FundDaysValued = counts.FundDaysValued;
        FundDaysIncomplete = counts.FundDaysIncomplete;
        AccountsWaiting = counts.AccountsWaiting;
        UnitPricesPublished = counts.UnitPricesPublished;
        UnitPricesHeld = counts.UnitPricesHeld;
        InstructionsDealt = counts.InstructionsDealt;
        InstructionsRejected = counts.InstructionsRejected;
        FundChargePayments = counts.FundChargePayments;
        PricingErrorsApplied = counts.PricingErrorsApplied;
        FundIncomeDays = counts.FundIncomeDays;
        FundIncomeDaysIncomplete = counts.FundIncomeDaysIncomplete;
        FundsIncomeWaiting = counts.FundsIncomeWaiting;
        FundAttributionDays = counts.FundAttributionDays;
        FundTaxQuartersWorkedOut = counts.FundTaxQuartersWorkedOut;
        FundTaxQuartersHeld = counts.FundTaxQuartersHeld;
        FundTaxLinesApplied = counts.FundTaxLinesApplied;
        FundLimitChecks = counts.FundLimitChecks;
        FundLimitBreachesOpened = counts.FundLimitBreachesOpened;
        FundLimitBreachesEnded = counts.FundLimitBreachesEnded;
        CompletedAt = completedAt;
    }
}
