using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R11 (docs/features/fund-dealing.md): an instruction is cancelled while it waits and before its
/// cut-off, and by nobody after it.</summary>
[Parallelizable]
public class DealingInstructionCancelTests : TestBase
{
    [Test]
    public async Task ACancel_BeforeTheCutOff_ReleasesWhatWasReserved()
    {
        var world = await DealingWorld.CreateAsync();
        var application = await DealingHttp.EnterAsync(world.Adviser, world.Application(4_000m));
        var redemption = await DealingHttp.EnterAsync(world.Adviser, world.Redemption("All"));
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        (await DealingHttp.CancelAsync(world.Adviser, application)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await DealingHttp.CancelAsync(world.Admin, redemption)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var stored = await DealingHttp.FindAsync(application);
        (stored.Status.ToString(), stored.CancelledByUserId).ShouldBe(("Cancelled", world.Fund.People.Adviser.Id));
        stored.CancelledAt!.Value.ShouldBeGreaterThan(before);
        (await world.ReservedAsync(world.CashId)).Cash.ShouldBe(0m);
        (await world.ReservedAsync(world.HolderId)).Units.ShouldBeEmpty();
        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.CancelAsync(world.Adviser, application), "", "This instruction is Cancelled and cannot be cancelled.");
    }

    [Test]
    public async Task AfterTheCutOff_NobodyCancels()
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingHttp.EnterAsync(world.Adviser, world.Application(4_000m));
        await DealingHttp.PassCutOffAsync(id);

        foreach (var token in new[] { world.Adviser, world.Admin })
        {
            await FundHttp.ShouldRefuseAsync(
                await DealingHttp.CancelAsync(token, id), "", "The cut-off of this instruction has passed, so it cannot be cancelled.");
        }

        (await DealingHttp.FindAsync(id)).Status.ToString().ShouldBe("Waiting");
        (await world.ReservedAsync(world.CashId)).Cash.ShouldBe(4_000m);
    }

    [Test]
    public async Task ADealtInstruction_IsNotCancelled()
    {
        var world = await DealingWorld.CreateAsync();
        var dealt = (await DealingHttp.IdsAsync(world.Admin, "?status=Dealt")).Single();

        await FundHttp.ShouldRefuseAsync(await DealingHttp.CancelAsync(world.Admin, dealt), "", "This instruction is Dealt and cannot be cancelled.");
    }

    [Test]
    public async Task ACancel_NeedsTheCurrentRowVersion_AndNamesNoTenant()
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingHttp.EnterAsync(world.Adviser, world.Application(10m));
        Task<HttpResponseMessage> PostAsync(object body) => TenantHttp.Send(HttpMethod.Post, $"{DealingHttp.Path}/{id}/cancel", world.Adviser, body);

        (await CustodialHttp.ErrorsAsync(await PostAsync(new { }))).Keys.ShouldBe(["RowVersion"]);
        (await CustodialHttp.ErrorsAsync(await PostAsync(new { rowVersion = DealingHttp.StaleRowVersion, tenantId = world.Fund.Tenant.PublicId })))
            .Keys.ShouldBe(["TenantId"]);
        var stale = await PostAsync(new { rowVersion = DealingHttp.StaleRowVersion });
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        (await DealingHttp.FindAsync(id)).Status.ToString().ShouldBe("Waiting");
    }

    /// <summary>R1: an instruction of another Tenant, of another Adviser's Customer, or unknown.</summary>
    [Test]
    public async Task AnInstructionOutOfScope_Returns404()
    {
        var world = await DealingWorld.CreateAsync();
        var other = await DealingWorld.CreateAsync(name: "South Advisory", code: "south-advisory");
        var foreign = await DealingHttp.EnterAsync(other.Adviser, other.Application(10m));
        var olga = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Fund.People.OtherCustomer.PublicId, "Olga", "NZD");
        await FundAccountHttp.AddCashAsync(olga, 100m);
        var unassigned = await DealingHttp.EnterAsync(world.Admin, world.Application(10m, olga));

        (await DealingHttp.CancelAsync(world.Admin, foreign)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DealingHttp.CancelAsync(world.Adviser, unassigned)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(
                HttpMethod.Post, $"{DealingHttp.Path}/{Guid.NewGuid()}/cancel", world.Admin, new { rowVersion = DealingHttp.StaleRowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DealingHttp.FindAsync(foreign)).Status.ToString().ShouldBe("Waiting");
    }
}
