using System.Net;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R33 and R36 (docs/features/fund-pricing-errors.md): the firm pays what the fund lost, by the
/// reference of the error, and an error is settled when no money is missing.</summary>
[Parallelizable]
public class PricingErrorFirmPaymentTests : TestBase
{
    private static async Task<BankStatementLine> CreditAsync(ClientMoneyAccount bank, decimal amount, string? reference)
    {
        var receipt = BankFeedHttp.Feed.AddReceipt(bank.AccountNumber, amount, "NZD", reference);
        await BankFeedHttp.RunAsync();
        return await BankFeedHttp.LineAsync(receipt.Id!);
    }

    private static void ShouldNotFit(BankStatementLine line) =>
        (line.Status, line.UnmatchedReason, line.PricingErrorId).ShouldBe((BankStatementLineStatus.Unmatched, UnmatchedReason.SettlementMismatch, null));

    [Test]
    public async Task TheFirmsPayment_ComesIntoTheFund_AndSettlesTheErrorWithTheCompensation()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        await world.Units.RunAsync(4);
        var (_, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        var cash = await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId);
        var error = await PricingErrorDb.FindAsync(id);
        (error.FirmPaymentAmount, error.FirmPaymentStatus).ShouldBe((20m, FirmPaymentStatus.AwaitingReceipt));

        var line = await CreditAsync(fundBank, 20m, $" {error.FirmPaymentReference.ToLowerInvariant()} ");

        (line.Status, line.MatchMethod, line.PricingErrorId, line.MatchedAccountId, line.MatchedTransactionId)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.PricingErrorPayment, error.Id, null, null));
        var posted = (await PricingErrorDb.OfSourceAsync(TransactionSourceKind.PricingErrorPayment, id)).ShouldHaveSingleItem();
        (posted.Type, posted.Memo, posted.CreatedBy, posted.CashLegs.Single().Amount, posted.CashLegs.Single().Role, posted.CashLegs.Single().CreatedBy)
            .ShouldBe((TransactionType.TransferIn, "Pricing error compensation", "system", 20m, CashLegRole.Principal, "system"));
        posted.BankReceiptDetail!.PayerName.ShouldBe(line.PayerName);
        (await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId)).ShouldBe(cash + 20m);
        var item = await ItemAsync(world.Admin, world.FundId, id);
        var payment = item.GetProperty("firmPayment");
        (FundHttp.Text(payment, "status"), payment.GetProperty("transactionId").GetGuid(), FundHttp.Text(payment, "receivedAt") is null)
            .ShouldBe(("Received", posted.PublicId, false));

        // R33: the line names the error and stays with it.
        var read = await StatementLineHttp.GetAsync(world.Admin, line.PublicId);
        (FundHttp.Text(read, "pricingErrorId"), FundHttp.Text(read.GetProperty("match"), "method")).ShouldBe((id.ToString(), "PricingErrorPayment"));
        await FundHttp.ShouldRefuseAsync(
            await StatementLineHttp.ActAsync(world.Admin, line.PublicId, "unmatch", new() { ["note"] = "Wrong" }), "Status",
            "This line is the firm's payment for a pricing error and cannot be unmatched.");

        // R36: the money of the former unit holder is still on its way.
        Flag(item, "settled").ShouldBe(false);
        (await ListAsync(world.Admin, world.FundId, "?open=true")).Count.ShouldBe(1);
        await DealingSettlementDb.PayAsync(world, (await DealingSettlementDb.OfAsync(world.FundId))[^1]);
        Flag(await ItemAsync(world.Admin, world.FundId, id), "settled").ShouldBe(true);
        (await ListAsync(world.Admin, world.FundId, "?open=true")).ShouldBeEmpty();
        Flag((await ListAsync(world.Admin, world.FundId)).Single(), "settled").ShouldBe(true);
    }

    /// <summary>R33: before the error is applied, another amount, a second one, and one on another bank account.</summary>
    [Test]
    public async Task ALineThatDoesNotFit_IsLeftForAPerson()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        var reference = (await PricingErrorDb.FindAsync(id)).FirmPaymentReference;

        ShouldNotFit(await CreditAsync(fundBank, 20m, reference));
        await world.Units.RunAsync(4);
        ShouldNotFit(await CreditAsync(fundBank, 19.99m, reference));
        (await CreditAsync(clientMoney, 20m, reference)).UnmatchedReason.ShouldBe(UnmatchedReason.NoReference);
        await PricingErrorDb.CloseAsync(world.Units.CashAccountId);
        ShouldNotFit(await CreditAsync(fundBank, 20m, reference));
        (await PricingErrorDb.OfSourceAsync(TransactionSourceKind.PricingErrorPayment, id)).ShouldBeEmpty();
        await PricingErrorDb.CloseAsync(world.Units.CashAccountId, AccountStatus.Open);

        var receipt = await CreditAsync(fundBank, 20m, reference);
        receipt.MatchMethod.ShouldBe(StatementLineMatchMethod.PricingErrorPayment);
        ShouldNotFit(await CreditAsync(fundBank, 20m, reference));

        // The bank takes it back: a person resolves that.
        var recall = new BankFeedLine(
            "fake-" + Guid.NewGuid().ToString("N"), DateOnly.FromDateTime(DateTime.UtcNow), BankLineDirection.Debit, 20m, "NZD", null, null, null,
            ReturnOf: receipt.OutsideId, ReturnReason: "Recalled");
        BankFeedHttp.Feed.Add(fundBank.AccountNumber, recall);
        await BankFeedHttp.RunAsync();
        var line = await BankFeedHttp.LineAsync(recall.Id!);
        (line.Status, line.UnmatchedReason).ShouldBe((BankStatementLineStatus.Unmatched, UnmatchedReason.RecallNotCovered));
        (await PricingErrorDb.OfSourceAsync(TransactionSourceKind.PricingErrorPayment, id)).ShouldHaveSingleItem().ReversedByTransactionId.ShouldBeNull();
    }

    /// <summary>R36: what is paid outside the platform counts too.</summary>
    [Test]
    public async Task AnErrorWithAPaymentOutsideThePlatform_IsSettledOnceThatIsRecorded()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await DecideAsync(world.Fund, id);
        await PricingErrorDb.CloseAsync(world.Taylor.AccountId);
        await world.RunAsync(PricingErrorWorld.June(18));
        var (_, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        (await CreditAsync(fundBank, 239.30m, (await PricingErrorDb.FindAsync(id)).FirmPaymentReference)).Status.ShouldBe(BankStatementLineStatus.Matched);
        Flag(await ItemAsync(world.Admin, world.FundId, id), "settled").ShouldBe(false);
        var line = (await LinesAsync(world.Admin, world.FundId, id, "?remedy=OutsidePlatform")).ShouldHaveSingleItem();

        (await TenantHttp.Send(
                HttpMethod.Post, Path(world.FundId, id, $"compensation-lines/{line.GetProperty("id").GetGuid()}/record-payment"), world.Admin,
                new { paidOn = PricingErrorWorld.June(18), note = "Cheque 1043", rowVersion = FundHttp.Text(line, "rowVersion") }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Flag(await ItemAsync(world.Admin, world.FundId, id), "settled").ShouldBe(true);
    }
}
