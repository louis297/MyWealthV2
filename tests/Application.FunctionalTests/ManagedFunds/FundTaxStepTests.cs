using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R19 to R26 (docs/features/fund-tax.md): the dealing step of a pricing day applies the tax of a ready quarter: units
/// are cancelled for it, or issued for a credit, at the price of the day.</summary>
[Parallelizable]
public class FundTaxStepTests : TestBase
{
    private static async Task<FundTaxQuarter> OnlyQuarterAsync(FundTaxWorld world) => (await world.QuartersAsync()).ShouldHaveSingleItem();

    private static async Task<List<FundTaxLine>> LinesAsync(FundTaxWorld world)
    {
        var quarter = (await world.QuartersAsync())[0];
        return world.Holders.Select(holder => quarter.Lines.Single(line => line.AccountId == holder.Account)).ToList();
    }

    private static async Task<decimal> HeldAsync(TaxHolder holder) => (await DealingDb.HoldingAsync(holder.AccountId))?.Quantity ?? 0m;

    /// <summary>§1.1, line by line, with the register, the holdings and the totals after it.</summary>
    [Test]
    public async Task TheQuarterOfTheExample_IsApplied_AtThePriceOfTheMonday()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await world.RiseAsync();

        var run = await world.RunAsync(Monday);

        var lines = await LinesAsync(world);
        lines.Select(line => (line.Outcome, line.AppliedRatePercent, line.HeldBefore, line.Units, line.Amount)).ShouldBe(
        [
            (FundTaxLineOutcome.UnitsCancelled, 28m, 400_000m, 165.4511m, 172.40m), (FundTaxLineOutcome.UnitsIssued, 17.5m, 200_000m, 9.4721m, -9.87m),
            (FundTaxLineOutcome.UnitsIssued, 10.5m, 120_000m, 40.3071m, -42m), (FundTaxLineOutcome.ZeroRated, 0m, 80_000m, 0m, 0m),
            (FundTaxLineOutcome.Exited, 0m, 0m, 0m, 0m)
        ]);
        lines.ShouldAllBe(line => line.Price == 1.0420m && line.AppliedAt > DateTimeOffset.UtcNow.AddMinutes(-10));
        lines.Select(line => line.TransactionId is not null).ShouldBe([true, true, true, false, false]);

        var quarter = await OnlyQuarterAsync(world);
        (quarter.Status, quarter.AppliedDay, quarter.Price, quarter.AppliedRunId).ShouldBe((FundTaxQuarterStatus.Applied, Monday, 1.0420m, run.Id));
        (quarter.UnitsCancelled, quarter.UnitsIssued, quarter.TaxPayable, quarter.PaymentStatus)
            .ShouldBe((165.4511m, 49.7792m, 120.53m, FundTaxPaymentStatus.Due));
        (run.FundTaxLinesApplied, run.FundsFailed).ShouldBe((5, 0));

        var register = await DealingDb.LinesAsync(world.FundId);
        register.Where(line => line.FundTaxLineId is not null)
            .Select(line => (line.FundTaxLineId, line.AccountId, line.Date, line.Kind, line.Reason, line.Units, (int?)line.TransactionId)).ShouldBe(
            [
                (lines[0].Id, world.A.Account, Monday, UnitRegisterLineKind.Cancellation, UnitRegisterLineReason.Tax, 165.4511m, lines[0].TransactionId),
                (lines[1].Id, world.B.Account, Monday, UnitRegisterLineKind.Issue, UnitRegisterLineReason.TaxCredit, 9.4721m, lines[1].TransactionId),
                (lines[2].Id, world.C.Account, Monday, UnitRegisterLineKind.Issue, UnitRegisterLineReason.TaxCredit, 40.3071m, lines[2].TransactionId)
            ]);
        UnitRegister.OnIssue(register).ShouldBe(799_884.3281m);
        (await DealingDb.ThroughAsync(world.FundId)).Dealt.ShouldBe(Monday);
    }

    /// <summary>R23: a cancellation releases cost and an issue adds none; neither moves cash nor has a manual source.</summary>
    [Test]
    public async Task TheUnitsMove_ByATransactionWithNoCash()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var lines = await LinesAsync(world);

        var (cancelled, issued) = (await FundTaxDb.TransactionAsync(lines[0].TransactionId!.Value), await FundTaxDb.TransactionAsync(lines[2].TransactionId!.Value));

        (cancelled.Type, cancelled.Memo, cancelled.Source, cancelled.CreatedBy)
            .ShouldBe((TransactionType.UnitCancellation, "PIE tax", TransactionSource.FundTax(lines[0].PublicId), "system"));
        (issued.Type, issued.Memo, issued.Source).ShouldBe((TransactionType.UnitIssue, "PIE tax credit", TransactionSource.FundTax(lines[2].PublicId)));
        new[] { cancelled, issued }.ShouldAllBe(row => row.CashLegs.Count == 0 && row.BookedAt > DateTimeOffset.UtcNow.AddMinutes(-10));
        cancelled.SecurityLegs.Select(leg => (leg.AccountId, leg.Quantity, leg.CostAmount)).ShouldBe([(world.A.Account, -165.4511m, -165.4511m)]);
        issued.SecurityLegs.Select(leg => (leg.AccountId, leg.Quantity, leg.CostAmount)).ShouldBe([(world.C.Account, 40.3071m, 0m)]);
        var detail = cancelled.UnitDealingDetail.ShouldNotBeNull();
        (detail.PricingDay, detail.UnitPrice, detail.Units).ShouldBe((Monday, 1.0420m, 165.4511m));

        (await HeldAsync(world.A), await HeldAsync(world.B), await HeldAsync(world.C), await HeldAsync(world.D), await HeldAsync(world.E))
            .ShouldBe((399_834.5489m, 200_009.4721m, 120_040.3071m, 80_000m, 0m));
        (await DealingDb.HoldingAsync(world.C.AccountId))!.CostAmount.ShouldBe(120_000m);
    }

    /// <summary>R13, R16, R19: the next quarter waits for this one, brings its foreign tax forward, and loses it at the end of the tax
    /// year.</summary>
    [Test]
    public async Task ASecondRun_AppliesNothingTwice_AndTheNextQuarterBringsForeignTaxForward()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var applied = await OnlyQuarterAsync(world);

        (await world.RunAsync(Monday)).FundTaxLinesApplied.ShouldBe(0);
        (await OnlyQuarterAsync(world)).AppliedAt.ShouldBe(applied.AppliedAt);
        await world.RunAsync(new DateOnly(2022, 3, 31));

        var next = (await world.QuartersAsync())[1];
        (next.TaxYear, next.Quarter, next.From, next.To, next.Status)
            .ShouldBe((2022, 4, new DateOnly(2022, 1, 1), new DateOnly(2022, 3, 31), FundTaxQuarterStatus.Ready));
        next.Lines.Select(line => line.AccountId).ShouldNotContain(world.E.Account);
        var c = next.Lines.Single(line => line.AccountId == world.C.Account);
        (c.ForeignTaxCreditsBroughtForward, c.ForeignTaxCreditsUsed, c.ForeignTaxCreditsForfeited, c.ForeignTaxCreditsCarriedForward, c.NetTax)
            .ShouldBe((2.35m, 0m, 2.35m, 0m, 0m));
        next.Lines.Where(line => line.AccountId != world.C.Account).ShouldAllBe(line => line.ForeignTaxCreditsBroughtForward == 0m);
    }

    /// <summary>R19: the price of the Monday is held, so the quarter waits for a day that is published.</summary>
    [Test]
    public async Task ADayWithNoPrice_MakesTheQuarterWait()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await world.RiseAsync(200_000m);
        await world.ChangeAsync(Monday.AddDays(1), -200_000m);
        await world.RunAsync(Monday.AddDays(1));
        (await OnlyQuarterAsync(world)).Status.ShouldBe(FundTaxQuarterStatus.Ready);

        (await FundUnitHttp.DecideAsync(world.Admin, world.FundId, Monday, "pass", new { reason = "The price of the bank was wrong." }))
            .IsSuccessStatusCode.ShouldBeTrue();
        await world.RunAsync(Monday.AddDays(1));

        var quarter = await OnlyQuarterAsync(world);
        (quarter.Status, quarter.AppliedDay, quarter.Price).ShouldBe((FundTaxQuarterStatus.Applied, Monday.AddDays(1), 1.0000m));
    }

    /// <summary>R18: a held quarter is not applied until it is released.</summary>
    [Test]
    public async Task AHeldQuarter_IsAppliedAfterItsRelease()
    {
        var world = await FundTaxWorld.WorkedOutAsync(complete: false);
        await world.RunAsync(Monday);
        var quarter = await OnlyQuarterAsync(world);
        (quarter.Status, quarter.AppliedDay).ShouldBe((FundTaxQuarterStatus.Held, null));

        (await FundTaxHttp.ReleaseAsync(
            world.Admin, world.FundId, quarter.PublicId, new { reason = "Settled.", rowVersion = Convert.ToBase64String(quarter.RowVersion) }))
            .IsSuccessStatusCode.ShouldBeTrue();
        await world.RunAsync(Monday.AddDays(1));

        quarter = await OnlyQuarterAsync(world);
        (quarter.Status, quarter.AppliedDay).ShouldBe((FundTaxQuarterStatus.Applied, Monday.AddDays(1)));
    }

    /// <summary>R21: what is left on the Account is worth less than its tax, so all of it goes and the rest is the unit holder's own to
    /// return.</summary>
    [Test]
    public async Task AResidualHolding_WorthLessThanItsTax_IsCancelledWhole()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await DealingDb.RedeemAsync(world.FundId, world.A.AccountId, RedemptionForm.Units, 399_600m, Monday);
        await world.RiseAsync();

        await world.RunAsync(Monday);

        var a = (await LinesAsync(world))[0];
        (a.Outcome, a.AppliedRatePercent, a.HeldBefore, a.Units, a.Amount, a.NetTax)
            .ShouldBe((FundTaxLineOutcome.Exited, 0m, 400m, 400m, 416.80m, 172.40m));
        (await HeldAsync(world.A)).ShouldBe(0m);
        (await OnlyQuarterAsync(world)).TaxPayable.ShouldBe(416.80m - 9.87m - 42m);
    }

    /// <summary>R25: the tax comes before a redemption that waits for a later day, which is dealt on what is left.</summary>
    [Test]
    public async Task AWaitingRedemption_IsDealtOnWhatTheTaxLeft()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await world.RiseAsync();
        var redemption = await DealingDb.RedeemAsync(world.FundId, world.A.AccountId, RedemptionForm.Units, 400_000m, Monday.AddDays(1));

        await world.RunAsync(Monday.AddDays(1));

        (await LinesAsync(world))[0].Units.ShouldBe(165.4511m);
        (await DealingHttp.FindAsync(redemption)).Units.ShouldBe(399_834.5489m);
        (await HeldAsync(world.A)).ShouldBe(0m);
    }

    /// <summary>R22: a firm that lowered its unit decimals still redeems a whole holding that has more.</summary>
    [Test]
    public async Task AWholeHolding_WithMoreDecimalsThanTheSettingsHaveNow_IsRedeemed()
    {
        var world = await FundTaxWorld.LaunchAsync();
        await FundAccountHttp.AddCashAsync(world.A.AccountId, 1_000m, FundValuationDb.At(Wednesday));
        await DealingDb.ApplyAsync(world.FundId, world.A.AccountId, 1_000m, Thursday);
        await world.ChangeAsync(Thursday, 42_000m);
        await world.RunAsync(Thursday);
        (await HeldAsync(world.A)).ShouldBe(400_959.6928m);
        await FundUnitDb.SetUnitDecimalsAsync(world.FundId, 2);
        await DealingDb.RedeemAsync(world.FundId, world.A.AccountId, RedemptionForm.All, null, Friday);

        var run = await world.RunAsync(Friday);

        (run.FundsFailed, run.InstructionsDealt).ShouldBe((0, 1));
        (await HeldAsync(world.A)).ShouldBe(0m);
    }

    /// <summary>R26: a line that fails is rolled back and stops the fund; those before it stay applied, and the next run goes on
    /// there.</summary>
    [Test]
    public async Task AFailedLine_StopsTheFund_AndTheNextRunGoesOnThere()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await world.RiseAsync();
        var c = (await LinesAsync(world))[2].Id;

        var failed = await FundTaxDb.RunFailingAsync(
            world.Fund.Tenant.Id, Monday, entity => entity is UnitRegisterLine { FundTaxLineId: { } line } && line == c);

        (failed.FundsProcessed, failed.FundsFailed, failed.FundTaxLinesApplied).ShouldBe((1, 1, 2));
        (await LinesAsync(world)).Select(line => line.Outcome is not null).ShouldBe([true, true, false, false, false]);
        (await OnlyQuarterAsync(world)).Status.ShouldBe(FundTaxQuarterStatus.Ready);
        (await DealingDb.ThroughAsync(world.FundId)).Dealt.ShouldBe(Sunday);
        (await HeldAsync(world.C)).ShouldBe(120_000m);

        var next = await world.RunAsync(Monday);

        (next.FundsFailed, next.FundTaxLinesApplied).ShouldBe((0, 3));
        var quarter = await OnlyQuarterAsync(world);
        (quarter.Status, quarter.TaxPayable).ShouldBe((FundTaxQuarterStatus.Applied, 120.53m));
        (await HeldAsync(world.A)).ShouldBe(399_834.5489m);
    }
}
