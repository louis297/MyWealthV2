using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>The two days, the five deals and the people of docs/features/fund-pricing-errors.md §1.1.</summary>
internal static class PricingErrorFixtures
{
    public const int Alex = 41;
    public const int Blair = 42;
    public const int RunId = 53;

    public const int Sam = 21;
    public const int Taylor = 22;
    public const int Jordan = 23;
    public const int Riley = 24;
    public const int Casey = 25;

    public static readonly DateOnly Tuesday = new(2027, 6, 8);
    public static readonly DateOnly Wednesday = new(2027, 6, 9);

    /// <summary>Monday 06-21: found, recorded, proposed and approved.</summary>
    public static readonly DateOnly Today = new(2027, 6, 21);
    public static readonly DateTimeOffset Now = new(2027, 6, 21, 9, 30, 5, TimeSpan.Zero);

    /// <summary>Wednesday 06-23 13:00: the run that prices, deals and applies Monday.</summary>
    public static readonly DateTimeOffset Applied = new(2027, 6, 23, 13, 0, 58, TimeSpan.Zero);

    public static readonly PricingErrorTerms Terms = new(
        "KORU consolidated 10 for 1 with the ex date 8 June.", Today, "One holding of the fund was counted at too high a value.");

    /// <summary>Priced and dealt through Thursday 06-17.</summary>
    public static ManagedFund Fund()
    {
        var fund = DealingFixtures.Fund();
        for (var day = fund.StartDate; day <= new DateOnly(2027, 6, 17); day = day.AddDays(1))
        {
            fund.MarkValued(day);
            fund.MarkPriced(day);
            fund.MarkDealt(day);
        }

        return fund;
    }

    public static UnitPrice PriceOf(ManagedFund fund, DateOnly day, decimal netAssetValue, decimal units, int id, bool held = false)
    {
        var stored = StoredValuation.From(
            fund.TenantId, 12, new AccountValuation(day, "NZD", netAssetValue, [], 0m, netAssetValue, true, 0), RunId, Now);
        var valuation = FundValuation.From(
            fund, day, [FundValuationLine.ForAccount(stored, new FundLineFold(FundValuationLineStatus.Counted, null, netAssetValue))],
            RunId, Now);
        var price = UnitPrice.WorkOut(fund, valuation, units, DealingFixtures.Settings(fund), null, registerDiffers: held, Now);
        price.Id = id;
        return price;
    }

    public static WorkedDay TuesdayOf(ManagedFund fund, decimal correctNetAssetValue = 1_102_160.00m) => new(
        PriceOf(fund, Tuesday, 1_107_560.00m, 1_001_508.1781m, 71), correctNetAssetValue, DealingFixtures.Settings(fund), 0.30m,
        [new AccruedFee(1.00m, 30.34410959m)],
        [
            Application(fund, Sam, 201, Tuesday, 20_000.00m, 1.1059m),
            Application(fund, Taylor, 202, Tuesday, 3_000.00m, 1.1059m),
            Redemption(fund, Jordan, 203, Tuesday, RedemptionForm.Units, 5_000.0000m, 60_000.0000m, 1.1059m)
        ]);

    public static WorkedDay WednesdayOf(ManagedFund fund, decimal correctNetAssetValue = 1_121_550.00m) => new(
        PriceOf(fund, Wednesday, 1_126_950.00m, 1_017_305.7184m, 72), correctNetAssetValue, DealingFixtures.Settings(fund), 0.30m,
        [new AccruedFee(1.00m, 30.87534247m)],
        [
            Application(fund, Riley, 204, Wednesday, 500.00m, 1.1078m),
            Redemption(fund, Casey, 205, Wednesday, RedemptionForm.All, null, 40_000.0000m, 1.1078m)
        ]);

    public static PricingErrorWorking Working(ManagedFund fund) => new([TuesdayOf(fund), WednesdayOf(fund)], 5.00m, 4, 2);

    public static WorkedDeal Application(
        ManagedFund fund, int accountId, int id, DateOnly day, decimal amount, decimal price) =>
        Dealt(
            DealingInstruction.EnterApplication(
                fund, DealingFixtures.AccountOf(accountId), amount, DealingFixtures.DayOf(day), null, DealingFixtures.Adviser, Now),
            id, price, 0m);

    public static WorkedDeal Redemption(
        ManagedFund fund, int accountId, int id, DateOnly day, RedemptionForm form, decimal? requested, decimal held, decimal price) =>
        Dealt(
            DealingInstruction.EnterRedemption(
                fund, DealingFixtures.AccountOf(accountId), form, requested, DealingFixtures.DayOf(day), null, DealingFixtures.Adviser, Now),
            id, price, held);

    public static PricingError Draft(ManagedFund? fund = null, PricingErrorTerms? terms = null, PricingErrorWorking? working = null)
    {
        fund ??= Fund();
        return PricingError.Record(fund, terms ?? Terms, working ?? Working(fund), Alex, Today, Now);
    }

    public static PricingError Proposed(PricingErrorOutcome outcome = PricingErrorOutcome.Material)
    {
        var error = Draft();
        error.Propose(outcome, "Both days are above the threshold.", Alex, Now.AddMinutes(30));
        return error;
    }

    public static PricingError Approved(PricingErrorOutcome outcome = PricingErrorOutcome.Material)
    {
        var error = Proposed(outcome);
        error.Approve(Blair, Now.AddMinutes(90));
        return error;
    }

    public static PricingErrorCompensationLine LineOf(PricingError error, int accountId) =>
        error.Lines.Single(line => line.AccountId == accountId);

    /// <summary>As the run of 06-23 leaves it: Sam's units and Taylor's money.</summary>
    public static PricingError AppliedError(bool outsidePlatform = false)
    {
        var error = Approved();
        LineOf(error, Sam).ApplyUnits(801, 901, Applied);
        if (outsidePlatform)
        {
            LineOf(error, Taylor).MarkOutsidePlatform(Applied);
        }
        else
        {
            LineOf(error, Taylor).ApplyPayment(802, Applied);
        }

        error.MarkApplied(Today, RunId, Applied);
        return error;
    }

    private static WorkedDeal Dealt(DealingInstruction instruction, int id, decimal price, decimal held)
    {
        instruction.Id = id;
        var deal = instruction.Kind == DealingInstructionKind.Application
            ? new UnitDeal(DealingRules.UnitsFor(instruction.RequestedAmount!.Value, price, 4), price, instruction.RequestedAmount.Value, false)
            : ToDeal(DealingRules.Redeem(
                instruction.Form!.Value, instruction.RequestedUnits ?? instruction.RequestedAmount, price, held, 0m, 4, 2), price);
        instruction.MarkDealt(deal, 500 + id, 600 + id, Now);
        return new WorkedDeal(instruction, held);
    }

    private static UnitDeal ToDeal(RedemptionDeal redeemed, decimal price) => new(redeemed.Units, price, redeemed.Money, redeemed.AllUnits);
}
