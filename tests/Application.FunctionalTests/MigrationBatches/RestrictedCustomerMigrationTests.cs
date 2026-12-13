using System.Net;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using static MyWealthV2.Application.FunctionalTests.MigrationBatches.MigrationBatchHttp;

namespace MyWealthV2.Application.FunctionalTests.MigrationBatches;

/// <summary>Due-diligence-decision R33, R36: an entry for an Account of a restricted Customer is the issue
/// <c>CustomerRestricted</c>, after <c>CustomerDisabled</c>, and the batch is not valid until the lift.</summary>
[Parallelizable]
public class RestrictedCustomerMigrationTests : TestBase
{
    [Test]
    public async Task ARestrictedCustomer_MakesTheBatchNotValid_UntilTheLift()
    {
        var world = await MigrationWorld.CreateAsync();
        var id = await CreateIdAsync(world.TenantAdmin, world.ValidBody());
        await FundAsync(world, id, 250000m);
        var restriction = await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Bank.Customer.PublicId);

        Codes(await GetAsync(world.TenantAdmin, id)).ShouldBe(["CustomerRestricted", "CustomerRestricted"]);
        var submit = await ActAsync(world.TenantAdmin, id, "submit");
        submit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Infrastructure.ProblemResponse.ReadAsync(submit)).Code.ShouldBe("migration_batch_not_valid");

        await RestrictionHttp.LiftAsync(world.TenantAdmin, world.Bank.Customer.PublicId, restriction);
        Codes(await GetAsync(world.TenantAdmin, id)).ShouldBeEmpty();
        (await ActAsync(world.TenantAdmin, id, "submit")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task ADisabledAndRestrictedCustomer_IsReportedDisabledFirst()
    {
        var world = await MigrationWorld.CreateAsync();
        var id = await CreateIdAsync(world.TenantAdmin, world.ValidBody());
        await FundAsync(world, id, 250000m);
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Bank.Customer.PublicId);
        await BankFeedHttp.SetCustomerDisabledAsync(world.Bank.Customer.Id, disabled: true);

        Codes(await GetAsync(world.TenantAdmin, id))
            .ShouldBe(["CustomerDisabled", "CustomerRestricted", "CustomerDisabled", "CustomerRestricted"]);
    }
}
