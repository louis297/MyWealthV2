using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-evidence R32 to R34: one document in full, each read of it recorded, and the list of reads.</summary>
[Parallelizable]
public class DocumentReadTests : TestBase
{
    [Test]
    public async Task TheFullRead_ReturnsTheNumber_AndRecordsTheCaller()
    {
        var (world, party) = await RecordedWorldAsync();
        var id = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);

        var document = await ReadAsync(await Send(
            HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), world.AdviserToken.AccessToken));

        document.GetProperty("id").GetGuid().ShouldBe(id);
        document.GetProperty("number").GetString().ShouldBe(Number);
        document.GetProperty("type").GetString().ShouldBe("Passport");
        document.GetProperty("recordedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        var read = Items(await ReadsAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, id)).ShouldHaveSingleItem();
        read.GetProperty("kind").GetString().ShouldBe("Number");
        read.GetProperty("fileId").ValueKind.ShouldBe(JsonValueKind.Null);
        read.GetProperty("readBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        read.GetProperty("readBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        read.GetProperty("readAt").GetString()!.ShouldEndWith("Z");
    }

    [Test]
    public async Task TheEvidenceRead_AndTheWriteOfADocument_AreNotRecorded()
    {
        var (world, party) = await RecordedWorldAsync();
        var before = await CountAsync<DocumentRead>();
        var id = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);

        await GetEvidenceAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await CountAsync<DocumentRead>()).ShouldBe(before);
        Items(await ReadsAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, id)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheList_IsNewestFirst_AndPaged()
    {
        var (world, party) = await RecordedWorldAsync();
        var id = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);
        await ReadAsync(await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), world.AdviserToken.AccessToken));
        await ReadAsync(await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), world.TenantAdmin.AccessToken));
        await ReadAsync(await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), world.SecondTenantAdmin.AccessToken));

        var all = await ReadsAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, id);
        var firstPage = await ReadsAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, id, "?page=1&pageSize=2");

        all.GetProperty("totalCount").GetInt32().ShouldBe(3);
        var readers = Items(all).Select(read => read.GetProperty("readBy").GetProperty("id").GetGuid()).ToArray();
        readers[2].ShouldBe(world.Adviser.PublicId);
        readers[1].ShouldNotBe(world.Adviser.PublicId);
        Items(all).Select(read => read.GetProperty("readAt").GetDateTimeOffset()).ShouldBeInOrder(SortDirection.Descending);
        Items(firstPage).Length.ShouldBe(2);
        firstPage.GetProperty("page").GetInt32().ShouldBe(1);
        firstPage.GetProperty("pageSize").GetInt32().ShouldBe(2);
        firstPage.GetProperty("totalCount").GetInt32().ShouldBe(3);
    }

    [Test]
    public async Task TheList_OfAnAdviser_Returns403()
    {
        var (world, party) = await RecordedWorldAsync();
        var id = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);

        (await Send(HttpMethod.Get, ReadsPath(world.Customer.PublicId, id), world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task SystemAdmin_AndCustomer_Return403_AndNoBearer_401()
    {
        var (world, party) = await RecordedWorldAsync();
        var id = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Get, ReadsPath(world.Customer.PublicId, id), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Get, ReadsPath(world.Customer.PublicId, id), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CountAsync<DocumentRead>()).ShouldBe(0);
    }

    [Test]
    public async Task ARemovedDocument_Is404OnTheFullRead_AndItsReadsAreStillListed()
    {
        var (world, party) = await RecordedWorldAsync();
        var id = await AddDocumentAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, party);
        await ReadAsync(await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), world.AdviserToken.AccessToken));
        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, id), world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, id), world.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Items(await ReadsAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, id)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task AnotherAdvisersCustomer_Returns404_AndRecordsNothing()
    {
        var (world, _) = await RecordedWorldAsync();
        var otherParty = await RecordAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var otherDocument = await AddDocumentAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, otherParty);

        (await Send(HttpMethod.Get, DocumentPath(world.OtherCustomer.PublicId, otherDocument), world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, otherDocument), world.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await CountAsync<DocumentRead>()).ShouldBe(0);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsDocument_Returns404_AndRecordsNothing()
    {
        var (world, _) = await RecordedWorldAsync();
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");
        var southDocument = await AddDocumentAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southParty);
        var token = world.TenantAdmin.AccessToken;

        foreach (var customer in new[] { south.Customer.PublicId, world.Customer.PublicId })
        {
            (await Send(HttpMethod.Get, DocumentPath(customer, southDocument), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Get, ReadsPath(customer, southDocument), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await CountAsync<DocumentRead>()).ShouldBe(0);
    }

    private static async Task<JsonElement> ReadsAsync(string accessToken, Guid customerId, Guid documentId, string query = "") =>
        await ReadAsync(await Send(HttpMethod.Get, ReadsPath(customerId, documentId) + query, accessToken));

    private static JsonElement[] Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToArray();
}
