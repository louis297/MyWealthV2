using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R1, R3, R16: <c>POST …/due-diligence/review/reasons</c>, a reason a person
/// raises.</summary>
[Parallelizable]
public class RaiseReviewReasonTests : TestBase
{
    private static async Task<NominatedWorld> ApprovedWorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        return world;
    }

    [Test]
    public async Task AnAdviser_RaisesOne_WithTheNote_ThePerson_AndTheApprovedSubmission()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;

        var id = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "  The customer sold their business. ");

        var item = (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldHaveSingleItem();
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("kind").GetString().ShouldBe("RaisedByPerson");
        item.GetProperty("status").GetString().ShouldBe("Open");
        item.GetProperty("note").GetString().ShouldBe("The customer sold their business.");
        item.GetProperty("raisedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        item.GetProperty("raisedBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        item.GetProperty("submission").GetInt32().ShouldBe(1);
        item.GetProperty("detail").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("answeredBy").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("closed").ValueKind.ShouldBe(JsonValueKind.Null);
        item.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["id", "kind", "status", "raisedAt", "raisedBy", "note", "submission", "detail", "answeredBy", "closed"],
            ignoreOrder: true);
        var stored = (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem();
        stored.RaisedByUserId.ShouldBe(world.Adviser.Id);
        stored.FactKey.ShouldBeNull();
    }

    [Test]
    public async Task ATenantAdmin_RaisesOne_AndTwoByHand_AreTwoReasons()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;

        await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, customer, "First.");
        await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, customer, "First.");

        (await ReviewHttp.StoredAsync(customer)).Count.ShouldBe(2);
    }

    [TestCase(null)]
    [TestCase("  ")]
    public async Task NoNote_IsRefusedAtNote_AndNothingIsWritten(string? note)
    {
        var world = await ApprovedWorldAsync();

        var response = await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, note);

        (await DecisionHttp.ErrorsAtAsync(response, "Note")).ShouldBe([ReviewHttp.NoteMessage]);
        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ANoteOf1001_IsRefusedAtNote()
    {
        var world = await ApprovedWorldAsync();

        var response = await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, new string('a', 1001));

        (await DecisionHttp.ErrorsAtAsync(response, "Note")).ShouldBe([ReviewHttp.NoteMessage]);
    }

    [Test]
    public async Task AFieldTheRuleDoesNotName_Is400()
    {
        var world = await ApprovedWorldAsync();

        var response = await DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.ReasonsPath(world.Customer.PublicId),
            world.AdviserToken.AccessToken, new { note = "Note.", kind = "ScheduledReview" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ACustomerWithNoRecord_IsRefusedAtStatus()
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "Note.");

        (await DecisionHttp.ErrorsAtAsync(response, "Status")).ShouldBe([ReviewHttp.NotApprovedMessage]);
    }

    [Test]
    public async Task ARecordInPreparation_IsRefusedAtStatus()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();

        var response = await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "Note.");

        (await DecisionHttp.ErrorsAtAsync(response, "Status")).ShouldBe([ReviewHttp.NotApprovedMessage]);
    }

    [Test]
    public async Task ADisabledCustomersApprovedRecord_TakesOne()
    {
        var world = await ApprovedWorldAsync();
        await ReviewHttp.DisableAsync(world.Customer.PublicId);

        await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.RaisedByPerson);
    }

    [Test]
    public async Task ASystemAdminAndACustomer_Get403_AndNoBearerIs401WithoutRedirect()
    {
        var world = await ApprovedWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        var customer = world.Customer.PublicId;

        (await ReviewHttp.RaiseResponseAsync(system.AccessToken, customer, "Note.")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ReviewHttp.RaiseResponseAsync(world.CustomerToken.AccessToken, customer, "Note.")).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.ReasonsPath(customer), world.CustomerToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var anonymous = await ReviewHttp.RaiseResponseAsync(null!, customer, "Note.");
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await ReviewHttp.StoredAsync(customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AndAnUnknownId_Are404()
    {
        var world = await ApprovedWorldAsync();
        await DueDiligenceFixture.ApproveAsync(world.OtherCustomer.PublicId);

        (await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, "Note.")).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.ReasonsPath(world.OtherCustomer.PublicId), world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, Guid.NewGuid(), "Note.")).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, world.Adviser.PublicId, "Note.")).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await ReviewHttp.StoredAsync(world.OtherCustomer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ACustomerOfAnotherTenant_Is404_AndNothingIsWritten()
    {
        var north = await ApprovedWorldAsync();
        var south = await ApprovedWorldAsync("South Advisory", "south-advisory");

        (await ReviewHttp.RaiseResponseAsync(south.TenantAdmin.AccessToken, north.Customer.PublicId, "Note.")).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.ReasonsPath(north.Customer.PublicId), south.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReviewHttp.StoredAsync(north.Customer.PublicId)).ShouldBeEmpty();
    }
}
