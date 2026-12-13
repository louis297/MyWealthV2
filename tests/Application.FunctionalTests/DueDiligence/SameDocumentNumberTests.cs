using System.Net;
using System.Text.Json;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-evidence R30: the same document under another Customer of the Tenant, shown and never
/// refused.</summary>
[Parallelizable]
public class SameDocumentNumberTests : TestBase
{
    [Test]
    public async Task ATenantAdmin_SeesTheOtherCustomerByName()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var otherParty = await RecordAsync(token, world.OtherCustomer.PublicId);
        await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty);

        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);

        var same = SameNumber(Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).Single());
        Customers(same).ShouldBe([(world.OtherCustomer.PublicId, world.OtherCustomer.Name)]);
        same.GetProperty("elsewhere").GetBoolean().ShouldBeFalse();
        var full = await ReadAsync(await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, document), token));
        Customers(SameNumber(full)).ShouldBe([(world.OtherCustomer.PublicId, world.OtherCustomer.Name)]);
    }

    [Test]
    public async Task TheAdviserOfBoth_SeesTheOther()
    {
        var (world, party) = await RecordedWorldAsync();
        var mia = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Mia Second", "mia@north-advisory.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        var token = world.AdviserToken.AccessToken;
        var miaParty = await RecordAsync(token, mia.PublicId);
        await AddDocumentAsync(token, mia.PublicId, miaParty, Passport("lm 654-321"));

        await AddDocumentAsync(token, world.Customer.PublicId, party);

        var same = SameNumber(Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).Single());
        Customers(same).ShouldBe([(mia.PublicId, mia.Name)]);
        same.GetProperty("elsewhere").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AnAdviserOfOne_LearnsThatAnotherExists_AndNotWho()
    {
        var (world, party) = await RecordedWorldAsync();
        var otherParty = await RecordAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        await AddDocumentAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, otherParty);
        var token = world.AdviserToken.AccessToken;

        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);

        var evidence = await GetEvidenceAsync(token, world.Customer.PublicId);
        var same = SameNumber(Documents(evidence).Single());
        Customers(same).ShouldBeEmpty();
        same.GetProperty("elsewhere").GetBoolean().ShouldBeTrue();
        evidence.ToString().ShouldNotContain(world.OtherCustomer.Name);
        evidence.ToString().ShouldNotContain(world.OtherCustomer.PublicId.ToString());
        var full = await ReadAsync(await Send(HttpMethod.Get, DocumentPath(world.Customer.PublicId, document), token));
        SameNumber(full).GetProperty("elsewhere").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task AnotherType_AnotherCountry_ARemovedDocument_TheSameCustomer_AndAnotherTenant_MatchNothing()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var otherParty = await RecordAsync(token, world.OtherCustomer.PublicId);
        var licence = Passport();
        licence["type"] = "DriverLicence";
        await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty, licence);
        await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty, Passport(country: "AU"));
        var removed = await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty);
        (await Send(HttpMethod.Delete, DocumentPath(world.OtherCustomer.PublicId, removed), token))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");
        await AddDocumentAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southParty);

        await AddDocumentAsync(token, world.Customer.PublicId, party);
        await AddDocumentAsync(token, world.Customer.PublicId, party);

        foreach (var document in Documents(await GetEvidenceAsync(token, world.Customer.PublicId)))
        {
            Customers(SameNumber(document)).ShouldBeEmpty();
            SameNumber(document).GetProperty("elsewhere").GetBoolean().ShouldBeFalse();
        }
    }

    [Test]
    public async Task ADocumentWithNoNumber_MatchesNothing()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var otherParty = await RecordAsync(token, world.OtherCustomer.PublicId);
        var birth = new Dictionary<string, object?> { ["type"] = "BirthCertificate", ["issuingCountry"] = "NZ" };
        await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty, birth);

        await AddDocumentAsync(token, world.Customer.PublicId, party, new Dictionary<string, object?>(birth));

        var same = SameNumber(Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).Single());
        Customers(same).ShouldBeEmpty();
        same.GetProperty("elsewhere").GetBoolean().ShouldBeFalse();
    }

    private static JsonElement SameNumber(JsonElement document) => document.GetProperty("sameNumber");

    private static (Guid Id, string Name)[] Customers(JsonElement sameNumber) =>
        sameNumber.GetProperty("customers").EnumerateArray()
            .Select(customer => (customer.GetProperty("id").GetGuid(), customer.GetProperty("name").GetString()!))
            .ToArray();
}
