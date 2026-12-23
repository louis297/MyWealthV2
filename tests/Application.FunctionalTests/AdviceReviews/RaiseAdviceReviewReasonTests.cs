using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R1, R3, R20: a person says why the advice of a Customer should be looked at again.</summary>
[Parallelizable]
public class RaiseAdviceReviewReasonTests : TestBase
{
    [Test]
    public async Task AnAdviserAndATenantAdmin_EachRaiseOne_ForACustomerWithNoAdvice_WithTheirNameAndTheNote()
    {
        var world = await NominatedWorld.CreateAsync();
        var customer = world.Customer.PublicId;
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var first = await RaiseAsync(world.AdviserToken.AccessToken, customer, $"  {Note}\n");
        var second = await RaiseAsync(world.TenantAdmin.AccessToken, customer);

        var stored = await StoredAsync(customer);
        stored.Select(reason => reason.PublicId).ShouldBe([first, second]);
        stored.ShouldAllBe(reason =>
            reason.Kind == AdviceReviewReasonKind.RaisedByPerson && reason.Status == AdviceReviewReasonStatus.Open
            && reason.FactKey == null && reason.DetailJson == null && reason.Note == Note
            && reason.AdviceRecordId == null && reason.AssignmentId == null && reason.TenantId == world.Tenant.Id);

        var item = (await ReviewAsync(world.AdviserToken.AccessToken, customer)).GetProperty("reasons")[0];
        AdviceHttp.Names(item).ShouldBe(ItemNames);
        IdOf(item).ShouldBe(first);
        (AdviceHttp.TextOf(item, "kind"), AdviceHttp.TextOf(item, "status"), AdviceHttp.TextOf(item, "note"))
            .ShouldBe(("RaisedByPerson", "Open", Note));
        AdviceHttp.Names(item.GetProperty("raisedBy")).ShouldBe(["id", "name"]);
        item.GetProperty("raisedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        AdviceHttp.TextOf(item.GetProperty("raisedBy"), "name").ShouldBe(world.Adviser.Name);
        item.GetProperty("raisedAt").GetDateTimeOffset().ShouldBeGreaterThan(before);
        foreach (var none in new[] { "adviceRecord", "account", "detail", "closed" })
        {
            item.GetProperty(none).ValueKind.ShouldBe(JsonValueKind.Null, none);
        }
    }

    [Test]
    public async Task ANoteThatIsMissing_Blank_OrTooLong_IsRefused_AndNothingIsWritten()
    {
        var world = await NominatedWorld.CreateAsync();
        var path = ReasonsPath(world.Customer.PublicId);
        foreach (var body in new object[] { new { }, new { note = (string?)null }, new { note = " \n " }, new { note = new string('n', 1001) } })
        {
            await AdviceHttp.ShouldBeRefusedAsync(
                await AdviceHttp.Send(HttpMethod.Post, path, world.AdviserToken.AccessToken, body), "Note", NoteMessage);
        }

        await AdviceHttp.Send(HttpMethod.Post, path, world.AdviserToken.AccessToken, new { note = Note, kind = "RiskProfileAge" })
            .ShouldBeAsync(HttpStatusCode.BadRequest);
        (await RowsAsync()).ShouldBe(0);

        await RaiseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, new string('n', 1000));
        (await RowsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task OnlyAHolderOfAdviceManage_InScopeOfTheCustomer_RaisesOne()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var path = ReasonsPath(world.OtherCustomer.PublicId);
        var body = new { note = Note };

        await AdviceHttp.Send(HttpMethod.Post, path, null, body).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[]
                 {
                     officer, (await AccountHttp.SignInSystemAdmin()).AccessToken, world.OtherCustomerToken.AccessToken
                 })
        {
            await AdviceHttp.Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { world.AdviserToken.AccessToken, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken })
        {
            await AdviceHttp.Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        foreach (var id in new[] { Guid.NewGuid(), world.Adviser.PublicId })
        {
            await AdviceHttp.Send(HttpMethod.Post, ReasonsPath(id), world.TenantAdmin.AccessToken, body)
                .ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await RowsAsync()).ShouldBe(0);
    }
}
