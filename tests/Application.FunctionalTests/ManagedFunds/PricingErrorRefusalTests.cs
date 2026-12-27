using System.Net;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R30 and R45 (docs/features/fund-pricing-errors.md): what an open pricing error and a compensation
/// stop.</summary>
[Parallelizable]
public class PricingErrorRefusalTests : TestBase
{
    [Test]
    public async Task ACompensation_IsNotReversedByHand()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await DecideAsync(world.Fund, id);
        await world.RunAsync(PricingErrorWorld.June(18));
        var posted = await PricingErrorDb.PostedAsync(id);
        posted.Select(row => row.Type).ShouldBe([TransactionType.UnitIssue, TransactionType.UnitCompensation]);

        foreach (var transaction in posted)
        {
            await FundHttp.ShouldRefuseAsync(
                await TransactionHttp.Send(HttpMethod.Post, $"/transactions/{transaction.PublicId}/reverse", world.Admin, body: null, Guid.NewGuid()),
                "", "A compensation for a pricing error is corrected by its fund.");
        }
    }

    [Test]
    public async Task AnAccountWhoseCompensationIsNotPaid_IsNotClosed_UntilTheMoneyArrived()
    {
        var (world, _) = await FormerHolderWorld.CreateAsync();
        await world.Units.RunAsync(4);

        await FundHttp.ShouldRefuseAsync(
            await AccountClosureHttp.PostAsync(world.Adviser, world.CashId, AccountClosureHttp.Body()), "AccountId",
            "The money of a compensation must arrive before the account can be closed.");

        await DealingSettlementDb.PayAsync(world, (await DealingSettlementDb.OfAsync(world.FundId))[^1]);
        var payee = await NominatedBankAccountHttp.AddAsync(world.Adviser, world.Fund.People.Customer.PublicId, currency: "NZD");
        await NominatedBankAccountHttp.VerifyAsync(world.Admin, payee);
        await AccountClosureHttp.RequestAsync(world.Adviser, world.CashId, payee);
    }

    /// <summary>The close asks for everything else of the fund first (fund-charges R35), so nothing of it is left here.</summary>
    [Test]
    public async Task TheAccountOfTheFundInItsBaseCurrency_StaysOpen_WhileAPricingErrorIsOpen()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.All, null, FundUnitWorld.Day(1));
        await world.Units.RunAsync(1);
        await DealingSettlementDb.PayAsync(world, (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem());
        var draft = await RecordAsync(world.Admin, world.FundId, Body(null, (FundUnitWorld.Day(1), 990_000m)));

        await FundHttp.ShouldRefuseAsync(
            await FundAccountHttp.SetOpenAsync(world.Admin, world.Units.CashAccountId, open: false), "",
            "Cannot close an account while a pricing error of the fund is open.");

        // Another currency of the fund has no part in it, and an error that is decided as not material stops nothing.
        var other = await world.Fund.OpenAsync("USD");
        (await FundAccountHttp.SetOpenAsync(world.Admin, other, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await DecideAsync(world.Fund, draft, "NotMaterial");
        (await FundAccountHttp.SetOpenAsync(world.Admin, world.Units.CashAccountId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
