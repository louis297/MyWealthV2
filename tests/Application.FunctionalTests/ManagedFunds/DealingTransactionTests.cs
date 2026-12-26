using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R21 and R45 (docs/features/fund-dealing.md): a Transaction of a deal says which deal it was.</summary>
[Parallelizable]
public class DealingTransactionTests : TestBase
{
    private static async Task<JsonElement> GetAsync(string token, Guid instructionId)
    {
        var id = (await DealingHttp.GetAsync(token, instructionId)).GetProperty("transactionId").GetGuid();
        return await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, $"/transactions/{id}", token), HttpStatusCode.OK);
    }

    [Test]
    public async Task ADeal_IsNamedOnItsTransaction_InTheItemAndInTheList()
    {
        var world = await DealingWorld.CreateAsync(new { priceMoveLimitPercent = 10m });
        await world.Units.ChangeAsync(1, 81_600.00m);
        var application = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        var redemption = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 12.5m, Day(1));
        (await world.Units.RunAsync(1)).InstructionsDealt.ShouldBe(2);

        foreach (var (instruction, type, units, token) in new[]
                 {
                     (application, "UnitIssue", 924.5562m, world.Customer), (redemption, "UnitCancellation", 12.5m, world.Adviser)
                 })
        {
            var item = await GetAsync(token, instruction);
            FundHttp.Text(item, "type").ShouldBe(type);
            ShouldName(item.GetProperty("unitDealing"), world, instruction, units);
            var listed = (await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, "/transactions?pageSize=100", token), HttpStatusCode.OK))
                .GetProperty("items").EnumerateArray().ToList();
            ShouldName(listed.Single(row => FundHttp.Text(row, "id") == FundHttp.Text(item, "id")).GetProperty("unitDealing"), world, instruction, units);
            listed.Where(row => FundHttp.Text(row, "type") is "TransferIn")
                .ShouldAllBe(row => row.GetProperty("unitDealing").ValueKind == JsonValueKind.Null);
        }
    }

    private static void ShouldName(JsonElement deal, DealingWorld world, Guid instruction, decimal units)
    {
        deal.ValueKind.ShouldBe(JsonValueKind.Object);
        (FundHttp.Text(deal, "managedFundId"), FundHttp.Text(deal, "managedFundName"), FundHttp.Text(deal, "dealingInstructionId"))
            .ShouldBe((world.FundId.ToString(), world.Fund.Fund.Name, instruction.ToString()));
        (FundHttp.Text(deal, "pricingDay"), deal.GetProperty("unitPrice").GetDecimal(), deal.GetProperty("units").GetDecimal())
            .ShouldBe(($"{Day(1):yyyy-MM-dd}", 1.0816m, units));
    }
}
