using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.Customers;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.Users.RelationshipHttp;

namespace MyWealthV2.Application.FunctionalTests.Users;

/// <summary>Due-diligence-file-and-register R1, R3 to R6, R10: the end of the business relationship of a Customer,
/// stated and withdrawn by a TenantAdmin, with its notes read with <c>customers.manage</c> only.</summary>
[Parallelizable]
public class RelationshipEndTests : TestBase
{
    [Test]
    public async Task ATenantAdmin_StatesAnEnd_WithTheNoteTrimmed_AndReadsIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var endedOn = Today;

        var id = await EvidenceHttp.CreatedIdAsync(await StateAsync(admin, world.Customer.PublicId, endedOn, $"  {Note} "));

        var end = (await ListAsync(admin, world.Customer.PublicId)).ShouldHaveSingleItem();
        end.GetProperty("id").GetGuid().ShouldBe(id);
        end.GetProperty("endedOn").GetString().ShouldBe(endedOn.ToString("yyyy-MM-dd"));
        end.GetProperty("note").GetString().ShouldBe(Note);
        end.GetProperty("recordedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        end.GetProperty("recordedBy").GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        end.GetProperty("recordedAt").GetString()!.ShouldEndWith("Z");
        end.GetProperty("withdrawn").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheDayAfterToday_IsTaken_AndTwoDaysAfter_OrADayBeforeTheCustomerWasCreated_AreRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await DecisionHttp.ErrorsAtAsync(await StateAsync(admin, world.Customer.PublicId, Today.AddDays(2)), "EndedOn"))
            .ShouldBe([BusinessRelationshipEnd.EndedOnMessage]);
        (await DecisionHttp.ErrorsAtAsync(await StateAsync(admin, world.Customer.PublicId, Today.AddDays(-1)), "EndedOn"))
            .ShouldBe([BusinessRelationshipEnd.EndedOnMessage]);
        (await StoredCountAsync(world.Customer.Id)).ShouldBe(0);

        await EvidenceHttp.CreatedIdAsync(await StateAsync(admin, world.Customer.PublicId, Today.AddDays(1)));
    }

    [Test]
    public async Task AnEndWithoutADay_OrWithoutANote_OrWithAnotherField_IsRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var path = Path(world.Customer.PublicId);

        (await DecisionHttp.ErrorsAtAsync(
                await CustomerHttp.Send(HttpMethod.Post, path, admin, new { note = Note }), "EndedOn"))
            .ShouldBe([BusinessRelationshipEnd.EndedOnMessage]);
        (await DecisionHttp.ErrorsAtAsync(await StateAsync(admin, world.Customer.PublicId, note: " "), "Note"))
            .ShouldBe([BusinessRelationshipEnd.NoteMessage]);
        (await DecisionHttp.ErrorsAtAsync(await StateAsync(admin, world.Customer.PublicId, note: new string('n', 1001)), "Note"))
            .ShouldBe([BusinessRelationshipEnd.NoteMessage]);
        (await CustomerHttp.Send(HttpMethod.Post, path, admin, new { endedOn = Today.ToString("yyyy-MM-dd"), note = Note, tenantId = 1 }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await StoredCountAsync(world.Customer.Id)).ShouldBe(0);
    }

    [Test]
    public async Task ASecondEndInForce_IsRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        await EvidenceHttp.CreatedIdAsync(await StateAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        (await DecisionHttp.ErrorsAtAsync(await StateAsync(world.SecondTenantAdmin.AccessToken, world.Customer.PublicId), "Status"))
            .ShouldBe([BusinessRelationshipEnd.InForceMessage]);
        (await StoredCountAsync(world.Customer.Id)).ShouldBe(1);
    }

    [TestCase("External")]
    [TestCase("Custodial")]
    public async Task ACustomerWithAnOpenAccount_IsRefused_AndNothingIsWritten(string custodyMode)
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        await AccountHttp.OpenAccountAsync(
            admin, world.Customer.PublicId, type: custodyMode == "Custodial" ? "Brokerage" : "Bank", currency: "USD", custodyMode: custodyMode);

        (await DecisionHttp.ErrorsAtAsync(await StateAsync(admin, world.Customer.PublicId), "Accounts"))
            .ShouldBe([BusinessRelationshipEnd.OpenAccountMessage]);
        (await StoredCountAsync(world.Customer.Id)).ShouldBe(0);

        await RelationshipFixture.CloseAccountsAsync(world.Customer.PublicId);
        await EvidenceHttp.CreatedIdAsync(await StateAsync(admin, world.Customer.PublicId));
    }

    [Test]
    public async Task AWithdrawal_KeepsWhoWhenAndTheNote_ASecondIsRefused_AndAnEndIsStatedAgainNewestFirst()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var first = await EvidenceHttp.CreatedIdAsync(await StateAsync(admin, world.Customer.PublicId));

        (await WithdrawAsync(world.SecondTenantAdmin.AccessToken, world.Customer.PublicId, first, " The customer came back. "))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var withdrawn = (await ListAsync(admin, world.Customer.PublicId)).ShouldHaveSingleItem().GetProperty("withdrawn");
        withdrawn.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tia Admin");
        withdrawn.GetProperty("note").GetString().ShouldBe("The customer came back.");
        withdrawn.GetProperty("at").GetString()!.ShouldEndWith("Z");
        (await DecisionHttp.ErrorsAtAsync(await WithdrawAsync(admin, world.Customer.PublicId, first), "Status"))
            .ShouldBe([BusinessRelationshipEnd.WithdrawnMessage]);

        var second = await EvidenceHttp.CreatedIdAsync(await StateAsync(admin, world.Customer.PublicId));
        (await ListAsync(admin, world.Customer.PublicId)).Select(row => row.GetProperty("id").GetGuid()).ShouldBe([second, first]);
    }

    [Test]
    public async Task AWithdrawalWithoutANote_IsRefused_AndTheEndStaysInForce()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = await EvidenceHttp.CreatedIdAsync(await StateAsync(admin, world.Customer.PublicId));

        (await DecisionHttp.ErrorsAtAsync(await WithdrawAsync(admin, world.Customer.PublicId, id, null), "Note"))
            .ShouldBe([BusinessRelationshipEnd.NoteMessage]);
        (await ListAsync(admin, world.Customer.PublicId)).ShouldHaveSingleItem().GetProperty("withdrawn").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ADisabledCustomer_HasAnEndStated_AsAnActiveOne()
    {
        var world = await NominatedWorld.CreateAsync();
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, disabled: true);

        await EvidenceHttp.CreatedIdAsync(await StateAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task AnAdviser_ACustomer_AndASystemAdmin_Get403OnTheThreeRoutes_AndNoBearerIs401()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await EvidenceHttp.CreatedIdAsync(await StateAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.CustomerToken.AccessToken, system.AccessToken })
        {
            (await StateAsync(token, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await WithdrawAsync(token, world.Customer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await CustomerHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), token)).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden);
        }

        (await StateAsync(null, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await WithdrawAsync(null, world.Customer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CustomerHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), null)).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await ListAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).ShouldHaveSingleItem()
            .GetProperty("withdrawn").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AnotherTenant_AnEndOfAnotherCustomer_AnUnknownId_AndAnIdThatIsNotACustomer_Are404_AndNothingChanges()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = await EvidenceHttp.CreatedIdAsync(await StateAsync(admin, world.Customer.PublicId));
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var other = south.TenantAdmin.AccessToken;

        (await StateAsync(other, world.OtherCustomer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WithdrawAsync(other, world.Customer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CustomerHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), other)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WithdrawAsync(admin, world.OtherCustomer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WithdrawAsync(admin, world.Customer.PublicId, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await StateAsync(admin, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await StateAsync(admin, world.Adviser.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await StoredCountAsync(world.OtherCustomer.Id)).ShouldBe(0);
        (await ListAsync(admin, world.Customer.PublicId)).ShouldHaveSingleItem().GetProperty("withdrawn").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }
}
