extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The confirm step, the result and the failure of a ledger repair (back-office-ledger BO-L10, BO-L11, BO-L13,
/// BO-L14), which the page tests cannot reach because they do not click.</summary>
public class LedgerRepairTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly LedgerAccountRef E1 = new(Guid.Parse("e1e1e1e1-0000-0000-0000-000000000001"), "E1", Guid.Empty, "External", "USD");
    private static readonly LedgerAccountRef E2 = new(Guid.Parse("e2e2e2e2-0000-0000-0000-000000000002"), "E2", Guid.Empty, "External", "USD");
    private static readonly LedgerAccountRef E3 = new(Guid.Parse("e3e3e3e3-0000-0000-0000-000000000003"), "E3", Guid.Empty, "External", "USD");
    private static readonly LedgerAccountRef E4 = new(Guid.Parse("e4e4e4e4-0000-0000-0000-000000000004"), "E4", Guid.Empty, "External", "USD");
    private static readonly LedgerInstrumentRef Aaa = new(Guid.Parse("11111111-cccc-0000-0000-000000000001"), "AAA", "Alpha", "USD");
    private static readonly LedgerInstrumentRef Bbb = new(Guid.Parse("22222222-cccc-0000-0000-000000000002"), "BBB", "Bravo", "USD");
    private static readonly LedgerInstrumentRef Ccc = new(Guid.Parse("33333333-cccc-0000-0000-000000000003"), "CCC", "Charlie", "USD");
    private static readonly LedgerInstrumentRef Ddd = new(Guid.Parse("44444444-cccc-0000-0000-000000000004"), "DDD", "Delta", "USD");

    private static readonly LedgerCheckHolding AaaE1 = Holding(E1, Aaa, "CostDiffers", differingLegs: 1);
    private static readonly LedgerCheckHolding BbbE2 = Holding(E2, Bbb, "CostDiffers", differingLegs: 2, projectionAgrees: false);
    private static readonly LedgerCheckHolding CccE3 = Holding(E3, Ccc, "Fault", differingLegs: 0);
    private static readonly LedgerCheckHolding DddE4 = Holding(E4, Ddd, "Agrees", differingLegs: 0, projectionAgrees: false);
    private static readonly IReadOnlyList<LedgerCheckHolding> Listed = [AaaE1, BbbE2, CccE3, DddE4];

    [Test]
    public void CanRebuild_EveryHoldingButAFault()
    {
        LedgerRepair.CanRebuild(AaaE1).ShouldBeTrue();
        LedgerRepair.CanRebuild(BbbE2).ShouldBeTrue();
        LedgerRepair.CanRebuild(DddE4).ShouldBeTrue("only its Holdings row differs");
        LedgerRepair.CanRebuild(CccE3).ShouldBeFalse();
    }

    [Test]
    public void Candidates_AreTheListedHoldingsOfTheScopeThatCanBeRebuilt()
    {
        LedgerRepair.Candidates(Listed, new RepairScope(TenantId)).ShouldBe([AaaE1, BbbE2, DddE4]);
        LedgerRepair.Candidates(Listed, new RepairScope(TenantId, E2.Id)).ShouldBe([BbbE2]);
        LedgerRepair.Candidates(Listed, new RepairScope(TenantId, E3.Id)).ShouldBeEmpty();
        LedgerRepair.Candidates(Listed, new RepairScope(TenantId, E2.Id, Bbb.Id)).ShouldBe([BbbE2]);
        LedgerRepair.Candidates(Listed, new RepairScope(TenantId, E2.Id, Aaa.Id)).ShouldBeEmpty();
    }

    [Test]
    public void Confirm_ForTheTenant_CountsTheHoldingsAndTheLegsThatDiffer()
    {
        LedgerRepair.Confirm(new RepairScope(TenantId), "Acme Wealth", [AaaE1, BbbE2, CccE3]).ShouldBe(
            "Repair 2 holdings of Acme Wealth? The cost of 3 sales or transfers out is restated to the cost of the walk, and the Holdings rows are written again. Every change is recorded. It cannot be undone here.");
    }

    [Test]
    public void Confirm_ForAnAccount_NamesTheAccount()
    {
        LedgerRepair.Confirm(new RepairScope(TenantId, E1.Id), "Acme Wealth", Listed).ShouldBe(
            "Repair 1 holding of E1? The cost of 1 sale or transfer out is restated to the cost of the walk, and the Holdings row is written again. Every change is recorded. It cannot be undone here.");
    }

    [Test]
    public void Confirm_ForOneHolding_NamesTheInstrumentAndTheAccount()
    {
        LedgerRepair.Confirm(new RepairScope(TenantId, E2.Id, Bbb.Id), "Acme Wealth", Listed).ShouldBe(
            "Repair BBB in E2? The cost of 2 sales or transfers out is restated to the cost of the walk, and the Holdings row is written again. Every change is recorded. It cannot be undone here.");
    }

    /// <summary>Back-office-managed-funds BO-F10.</summary>
    [Test]
    public void Confirm_ForAnAccountOfAFund_NamesTheFund()
    {
        var account = new LedgerAccountRef(
            Guid.NewGuid(), "North Balanced Fund USD", null, "Custodial", "USD", Guid.NewGuid(), "North Balanced Fund");
        var listed = new[] { Holding(account, Aaa, "CostDiffers", differingLegs: 1) };

        LedgerRepair.Confirm(new RepairScope(TenantId, account.Id), "Acme Wealth", listed)
            .ShouldStartWith("Repair 1 holding of North Balanced Fund USD (fund account of North Balanced Fund)?");
        LedgerRepair.Confirm(new RepairScope(TenantId, account.Id, Aaa.Id), "Acme Wealth", listed)
            .ShouldStartWith("Repair AAA in North Balanced Fund USD (fund account of North Balanced Fund)?");
    }

    [Test]
    public void Confirm_WhenNoLegDiffers_LeavesOutTheSentenceAboutTheCost()
    {
        LedgerRepair.Confirm(new RepairScope(TenantId, E4.Id, Ddd.Id), "Acme Wealth", Listed).ShouldBe(
            "Repair DDD in E4? The Holdings row is written again. Every change is recorded. It cannot be undone here.");
        LedgerRepair.Confirm(new RepairScope(TenantId), "Acme Wealth", [DddE4, DddE4 with { Instrument = Aaa }]).ShouldBe(
            "Repair 2 holdings of Acme Wealth? The Holdings rows are written again. Every change is recorded. It cannot be undone here.");
    }

    [Test]
    public void Result_CountsWhatWasDone_AndNamesWhyAHoldingWasNotRebuilt()
    {
        var fault = new LedgerWalkFault("ReleaseFromNothing", 1, Guid.NewGuid(), new DateTimeOffset(2026, 6, 1, 1, 0, 0, TimeSpan.Zero));
        var result = new RepairLedgerResult(
            TenantId, null, null, 4, 0,
            [
                new RebuiltHolding(Guid.NewGuid(), E1, Aaa, 230m, "USD", 1581.25m, 1495m, 1),
                new RebuiltHolding(Guid.NewGuid(), E2, Bbb, 160m, "USD", 1630m, 2080m, 2),
                new RebuiltHolding(Guid.NewGuid(), E4, Ddd, 10m, "USD", 100m, 100m, 0)
            ],
            [new NotRebuiltHolding(E3, Ccc, "Fault", fault)]);

        LedgerRepair.Counts(result).ShouldBe("Checked 4 holdings: 3 rebuilt, 1 not rebuilt, 0 unchanged.");
        LedgerRepair.IsNothing(result).ShouldBeFalse();
        LedgerRepair.Reason(result.NotRebuilt[0]).ShouldBe(
            "Fault at step 1: A sale or a transfer out with nothing held (2026-06-01 01:00 UTC)");
        LedgerRepair.Reason(new NotRebuiltHolding(E2, Bbb, "Unbalanced", null)).ShouldBe(
            "A reversed transaction and its reversal do not cancel on this holding. Report it.");
    }

    [Test]
    public void Result_WithNothingRebuiltAndNothingLeft_IsNothingToRepair()
    {
        var result = new RepairLedgerResult(TenantId, null, null, 4, 4, [], []);

        LedgerRepair.IsNothing(result).ShouldBeTrue();
        LedgerRepair.NothingToRepair.ShouldBe("Nothing to repair.");
        LedgerRepair.Counts(new RepairLedgerResult(TenantId, null, null, 1, 1, [], [])).ShouldBe(
            "Checked 1 holding: 0 rebuilt, 0 not rebuilt, 1 unchanged.");
    }

    [Test]
    public void Failed_SaysWhatStaysRepairedAndWhatToDo() =>
        LedgerRepair.Failed.ShouldBe(
            "The repair did not finish. Accounts repaired before the failure stay repaired. The check below shows what is left; repair again to continue.");

    [Test]
    public void Problem_ShowsTheMessageOfA400OrA404()
    {
        LedgerText.Problem(new PlatformApiException(400, """{"title":"One or more validation errors occurred.","status":400,"errors":{"AccountId":["'Account Id' must not be empty."]}}"""))
            .ShouldBe("'Account Id' must not be empty.");
        LedgerText.Problem(new PlatformApiException(404, """{"title":"The specified resource was not found.","status":404,"detail":"Entity \"Account\" (x) was not found."}"""))
            .ShouldBe("Entity \"Account\" (x) was not found.");
        LedgerText.Problem(new PlatformApiException(404, """{"title":"The specified resource was not found.","status":404}"""))
            .ShouldBe("The specified resource was not found.");
        LedgerText.Problem(new PlatformApiException(400, "not json")).ShouldBe("not json");
    }

    private static LedgerCheckHolding Holding(
        LedgerAccountRef account, LedgerInstrumentRef instrument, string status, int differingLegs, bool projectionAgrees = true) =>
        new(account, instrument, status, new LedgerFigure(1m, 1m), new LedgerFigure(1m, 1m), projectionAgrees, new LedgerFigure(1m, 1m),
            0m, differingLegs, 0, null, []);
}
