using System.Net;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.InKindTransfers;

/// <summary>Due-diligence-decision R33, R34, R36: a transfer of securities in for a restricted Customer is refused at the
/// request and at the approval; a transfer out goes on.</summary>
[Parallelizable]
public class RestrictedCustomerTransferTests : TestBase
{
    private const string Action = "transfer securities in";

    [Test]
    public async Task ARequestIn_ForARestrictedCustomer_IsRefused_AndAfterTheLiftIsTaken()
    {
        var world = await TransferWorld.CreateAsync();
        var restriction = await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        await RestrictionHttp.ShouldBeRestrictedAsync(await TransferHttp.PostAsync(world.Adviser, world.Body("In")), Action);
        (await TransferHttp.ListIdsAsync(world.TenantAdmin)).ShouldBeEmpty();

        await RestrictionHttp.LiftAsync(world.TenantAdmin, world.Customer.PublicId, restriction);
        await world.RequestAsync("In");
    }

    [Test]
    public async Task TheApprovalOfARequestIn_IsRefusedOnceTheCustomerIsRestricted()
    {
        var world = await TransferWorld.CreateAsync();
        var id = await world.RequestAsync("In");
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        await RestrictionHttp.ShouldBeRestrictedAsync(await TransferHttp.ActAsync(world.TenantAdmin, id, "approve"), Action);
        (await TransferHttp.TransferAsync(id)).Status.ShouldBe(InKindTransferStatus.Requested);
    }

    [Test]
    public async Task ATransferOut_IsRequestedAndApproved_ForARestrictedCustomer()
    {
        var world = await TransferWorld.CreateAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        var id = await world.RequestAsync("Out", 40m);
        var approve = await TransferHttp.ActAsync(world.TenantAdmin, id, "approve");

        approve.StatusCode.ShouldBe(HttpStatusCode.NoContent, await approve.Content.ReadAsStringAsync());
        (await TransferHttp.TransferAsync(id)).Status.ShouldBe(InKindTransferStatus.Approved);
    }
}
