using System.Net;
using System.Text.Json;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R1, R2, R25 and R44 (docs/features/fund-dealing.md §8): the dealing settlements of a fund, read and
/// paid again.</summary>
[Parallelizable]
public class DealingSettlementRouteTests : TestBase
{
    private static readonly string StaleRowVersion = Convert.ToBase64String(new byte[8]);

    private static string Path(Guid fundId, Guid? id = null) =>
        $"{FundHttp.Path}/{fundId}/dealing-settlements{(id is null ? "" : $"/{id}")}";

    private static async Task<JsonElement> GetAsync(string token, string path) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, token), HttpStatusCode.OK);

    private static async Task<List<Guid>> IdsAsync(DealingWorld world, string query = "") =>
        (await GetAsync(world.Admin, Path(world.FundId) + query)).GetProperty("items").EnumerateArray()
        .Select(item => item.GetProperty("id").GetGuid()).ToList();

    private static async Task<HttpResponseMessage> PayAsync(DealingWorld world, Guid id, string? rowVersion = null) =>
        await TenantHttp.Send(
            HttpMethod.Post, $"{Path(world.FundId, id)}/pay", world.Admin,
            new { rowVersion = rowVersion ?? (await GetAsync(world.Admin, Path(world.FundId, id))).GetProperty("rowVersion").GetString() });

    /// <summary>1,000.00 in and 2,000.00 out on the Tuesday, and 1,500.00 in on the Wednesday.</summary>
    private static async Task<(DealingWorld World, List<DealingSettlement> Settlements)> DealtAsync()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, Day(1));
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 900m, Day(2));
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 600m, Day(2));
        await world.Units.RunAsync(2);
        var settlements = await DealingSettlementDb.OfAsync(world.FundId);
        settlements.Count.ShouldBe(3);
        return (world, settlements);
    }

    [Test]
    public async Task TheList_IsNewestDayFirst_ThenApplications_AndTakesTheFilters()
    {
        var (world, settlements) = await DealtAsync();
        var (applications, redemptions, later) = (settlements[0], settlements[1], settlements[2]);
        BankFeedHttp.Payments.Answer(BankPaymentResult.Rejected(PaymentRejectReason.Refused));
        await BankFeedHttp.SendAsync();

        var list = await GetAsync(world.Admin, Path(world.FundId));

        list.GetProperty("totalCount").GetInt32().ShouldBe(3);
        var items = list.GetProperty("items").EnumerateArray().ToList();
        items.Select(item => item.GetProperty("id").GetGuid()).ShouldBe([later.PublicId, applications.PublicId, redemptions.PublicId]);
        items[0].EnumerateObject().Select(field => field.Name).ShouldBe([
            "id", "pricingDay", "direction", "currency", "amount", "instructionCount", "reference", "status", "failure", "paidAt", "receivedAt"]);
        (FundHttp.Text(items[0], "pricingDay"), FundHttp.Text(items[0], "direction"), FundHttp.Text(items[0], "currency"),
                items[0].GetProperty("amount").GetDecimal(), items[0].GetProperty("instructionCount").GetInt32(), FundHttp.Text(items[0], "reference"))
            .ShouldBe((Day(2).ToString("yyyy-MM-dd"), "Applications", "NZD", 1_500m, 2, later.Reference));
        (FundHttp.Text(items[1], "status"), FundHttp.Text(items[1], "failure")).ShouldBe(("PaymentFailed", "PaymentRejected"));

        (await IdsAsync(world, "?direction=redemptions")).ShouldBe([redemptions.PublicId]);
        (await IdsAsync(world, "?status=PaymentFailed,Completed")).ShouldBe([applications.PublicId]);
        (await IdsAsync(world, "?open=true")).Count.ShouldBe(3);
        (await IdsAsync(world, "?page=2&pageSize=2")).ShouldBe([redemptions.PublicId]);
    }

    [TestCase("status=Late", "Status")]
    [TestCase("direction=Up", "Direction")]
    [TestCase("pageSize=101", "PageSize")]
    [TestCase("tenantId=7f1f5e4e-6d2f-4d0a-9d44-0f2c3b1a5e6d", "TenantId")]
    public async Task AWrongFilter_Is400(string query, string field)
    {
        var world = await FundWorld.CreateAsync("NZD");

        var response = await TenantHttp.Send(HttpMethod.Get, $"{Path(world.FundId)}?{query}", world.Admin);

        (await FundHttp.JsonAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue();
    }

    [Test]
    public async Task TheItem_HasBothBankAccounts_ItsInstructions_AndItsPayments()
    {
        var (world, settlements) = await DealtAsync();
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);

        var item = await GetAsync(world.Admin, Path(world.FundId, settlements[1].PublicId));

        item.EnumerateObject().Select(field => field.Name).ShouldBe([
            "id", "pricingDay", "direction", "currency", "amount", "instructionCount", "reference", "status", "failure", "paidAt", "receivedAt",
            "payingAccount", "receivingAccount", "instructions", "compensationLines", "payments", "rowVersion"]);
        foreach (var (side, kind, bank) in new[]
                 {
                     ("payingAccount", "FundBankAccount", fundBank), ("receivingAccount", "ClientMoneyAccount", clientMoney)
                 })
        {
            var account = item.GetProperty(side);
            (FundHttp.Text(account, "kind"), FundHttp.Text(account, "id"), FundHttp.Text(account, "accountName"))
                .ShouldBe((kind, bank.PublicId.ToString(), bank.AccountName));
            FundHttp.Text(account, "accountNumber")!.ShouldStartWith("****");
        }

        var instruction = item.GetProperty("instructions").EnumerateArray().ShouldHaveSingleItem();
        instruction.EnumerateObject().Select(field => field.Name).ShouldBe(["id", "accountName", "customerName", "amount"]);
        (FundHttp.Text(instruction, "accountName"), instruction.GetProperty("amount").GetDecimal()).ShouldBe(("Units", 2_000m));
        var payment = item.GetProperty("payments").EnumerateArray().ShouldHaveSingleItem();
        (FundHttp.Text(payment, "status"), payment.GetProperty("attempts").GetInt32(), FundHttp.Text(payment, "lastFailure")).ShouldBe(("Pending", 0, null));
    }

    /// <summary>R1, R2: read and paid by whoever manages the fund, and read by the officer and the SystemAdmin.</summary>
    [Test]
    public async Task OnlyTheRolesOfAFund_ReadThem_AndOnlyATenantAdminPays()
    {
        var (world, settlements) = await DealtAsync();
        var item = Path(world.FundId, settlements[0].PublicId);
        foreach (var (token, reads) in new[]
                 {
                     (world.Admin, true), (world.Fund.Officer, true), (world.Fund.System, true), (world.Adviser, false), (world.Customer, false)
                 })
        {
            var expected = reads ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
            (await TenantHttp.Send(HttpMethod.Get, Path(world.FundId), token)).StatusCode.ShouldBe(expected);
            (await TenantHttp.Send(HttpMethod.Get, item, token)).StatusCode.ShouldBe(expected);
        }

        foreach (var token in new[] { world.Fund.Officer, world.Fund.System, world.Adviser, world.Customer })
        {
            (await TenantHttp.Send(HttpMethod.Post, $"{item}/pay", token, new { rowVersion = StaleRowVersion })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await TenantHttp.Send(HttpMethod.Get, item, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task TheSettlementOfAnotherTenant_OrOfAnotherFund_Is404()
    {
        var (world, settlements) = await DealtAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        var secondFund = await FundOutsideHttp.InsertFundAsync(world.Fund.Tenant.Id, "South Fund", "NZD");
        var id = settlements[0].PublicId;

        foreach (var (token, fundId) in new[] { (other.Admin, world.FundId), (other.Admin, other.FundId), (world.Admin, secondFund.PublicId) })
        {
            (await TenantHttp.Send(HttpMethod.Get, Path(fundId, id), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TenantHttp.Send(HttpMethod.Post, $"{Path(fundId, id)}/pay", token, new { rowVersion = StaleRowVersion }))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await TenantHttp.Send(HttpMethod.Get, Path(world.FundId), other.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DealingSettlementDb.PaymentsAsync(settlements[0].Id)).ShouldHaveSingleItem();
    }

    /// <summary>R25: after a refusal, with a new payment and a new instruction id.</summary>
    [Test]
    public async Task ASettlementWhosePaymentFailed_IsPaidAgain_AndOneThatIsBeingPaidIsNot()
    {
        var (world, settlements) = await DealtAsync();
        var applications = settlements[0];
        BankFeedHttp.Payments.Answer(BankPaymentResult.Rejected(PaymentRejectReason.Refused));
        await BankFeedHttp.SendAsync();

        (await PayAsync(world, applications.PublicId, StaleRowVersion)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, settlements[1].PublicId), "Status", "This settlement is AwaitingPayment and cannot be paid again.");

        (await PayAsync(world, applications.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var paying = await DealingSettlementDb.FindAsync(applications.Id);
        (paying.Status, paying.Failure).ShouldBe((DealingSettlementStatus.AwaitingPayment, null));
        var payments = await DealingSettlementDb.PaymentsAsync(applications.Id);
        payments.Select(row => (row.Status, row.Amount)).ShouldBe([(OutgoingPaymentStatus.Rejected, 1_000m), (OutgoingPaymentStatus.Pending, 1_000m)]);
        payments[1].InstructionPublicId.ShouldNotBe(payments[0].InstructionPublicId);
        payments[1].CreatedBy.ShouldNotBe("system");
    }

    /// <summary>R25: a TenantAdmin has it paid once the fund has the cash. The amount that waits does not stand in its own
    /// way.</summary>
    [Test]
    public async Task ASettlementThatAwaitsCash_IsPaid_WhenTheFundHasIt()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingSettlementDb.SpendAsync(world, 998_500m);
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, Day(1));
        await world.Units.RunAsync(1);
        var settlement = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        settlement.Status.ShouldBe(DealingSettlementStatus.AwaitingCash);

        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, settlement.PublicId), "Status", "The fund account can pay 1,500.00 NZD and this settlement is 2,000.00 NZD.");
        await FundAccountHttp.AddCashAsync(world.Units.CashAccountId, 500m);
        (await PayAsync(world, settlement.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await DealingSettlementDb.FindAsync(settlement.Id)).Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);
        (await DealingSettlementDb.PaymentsAsync(settlement.Id)).ShouldHaveSingleItem().Amount.ShouldBe(2_000m);
        (await world.ReservedAsync(world.Units.CashAccountId)).Cash.ShouldBe(2_000m);
    }

    /// <summary>R23, R25: the bank accounts that are active when it is paid are the ones it names from then on.</summary>
    [Test]
    public async Task ASettlementWithNoBankAccount_IsPaid_WhenBothSidesHaveOne()
    {
        var world = await DealingWorld.CreateAsync();
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        await DealingSettlementDb.SetActiveAsync(fundBank.Id, active: false);
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await world.Units.RunAsync(1);
        var settlement = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();

        (await GetAsync(world.Admin, Path(world.FundId, settlement.PublicId))).GetProperty("receivingAccount").ValueKind.ShouldBe(JsonValueKind.Null);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, settlement.PublicId), "Status", "The fund has no active bank account in NZD.");
        await DealingSettlementDb.SetActiveAsync(clientMoney.Id, active: false);
        await DealingSettlementDb.SetActiveAsync(fundBank.Id, active: true);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, settlement.PublicId), "Status", "The firm has no active client money account in NZD.");
        await DealingSettlementDb.SetActiveAsync(clientMoney.Id, active: true);
        (await PayAsync(world, settlement.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var paying = await DealingSettlementDb.FindAsync(settlement.Id);
        (paying.Status, paying.ClientMoneyAccountId, paying.FundBankAccountId)
            .ShouldBe((DealingSettlementStatus.AwaitingPayment, clientMoney.Id, fundBank.Id));
    }
}
