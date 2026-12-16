using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R14, R32: <c>OwnerChange</c>, an in-kind transfer that changes the beneficial owner.</summary>
[Parallelizable]
public class OwnerChangeRuleTests : TestBase
{
    private static async Task<Guid> RequestAsync(TransferWorld world, string direction, bool changesOwner)
    {
        var body = world.Body(direction, direction == "Out" ? 10m : 100m);
        body["changesBeneficialOwner"] = changesOwner;
        return await TransferHttp.RequestAsync(world.Adviser, body);
    }

    [TestCase("In")]
    [TestCase("Out")]
    public async Task ATransferThatChangesTheOwner_RaisesOneAlert_WithItsDirection_TheAccountAndTheBand(string direction)
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        var transfer = await RequestAsync(world, direction, changesOwner: true);

        var outcome = await MonitoringDb.CheckAsync(world.Tenant.Id);

        outcome.Written.ShouldBe(1);
        var alert = (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        alert.Rule.ShouldBe(MonitoringRule.OwnerChange);
        alert.SubjectKind.ShouldBe(AlertSubjectKind.InKindTransfer);
        alert.Band.ShouldBe(RiskBand.Low);
        var item = await MonitoringHttp.GetAsync(world.TenantAdmin, $"/monitoring-alerts/{alert.PublicId}");
        item.GetProperty("subject").GetProperty("kind").GetString().ShouldBe("InKindTransfer");
        item.GetProperty("subject").GetProperty("id").GetGuid().ShouldBe(transfer);
        item.GetProperty("accountId").GetGuid().ShouldBe(world.AccountId);
        item.GetProperty("band").GetString().ShouldBe("Low");
        JsonSerializer.Serialize(item.GetProperty("detail")).ShouldBe($$"""{"direction":"{{direction}}"}""");
        item.GetProperty("raisedBy").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ATransferThatKeepsTheOwner_RaisesNothing()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.OwnerChange]);
        await RequestAsync(world, "In", changesOwner: false);

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(0);
        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task WhileTheRuleIsOffTheList_ATransferRaisesNothing()
    {
        var world = await TransferWorld.CreateAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.NewPayee]);
        await RequestAsync(world, "In", changesOwner: true);

        (await MonitoringDb.CheckAsync(world.Tenant.Id)).Written.ShouldBe(0);
        (await MonitoringDb.AlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }
}
