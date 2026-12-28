using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.Interest;

/// <summary>Fund-tax-statements R1, R4 to R6 and R48 (docs/features/fund-tax-statements.md): the IRD number of a Customer over
/// HTTP: stored, masked on every read, and removed.</summary>
[Parallelizable]
public class CustomerIrdNumberRouteTests : TestBase
{
    private const string Number = "35901981";
    private const string NotValid = "IrdNumber is not a valid IRD number.";
    private const string NotHeld = "Record on the tax profile that the IRD number is held first.";

    private static string Path(Guid customerId) => $"{TaxProfileHttp.Path(customerId)}/ird-number";

    private static Task<HttpResponseMessage> StoreAsync(string? token, Guid customerId, string? number = Number) =>
        TaxProfileHttp.Send(HttpMethod.Put, Path(customerId), token, new Dictionary<string, object?> { ["irdNumber"] = number });

    private static Task<HttpResponseMessage> RemoveAsync(string? token, Guid customerId) =>
        TaxProfileHttp.Send(HttpMethod.Delete, Path(customerId), token);

    private static async Task ShouldBeNoContentAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task ShouldRefuseAsync(Task<HttpResponseMessage> request, string field, string message)
    {
        var response = await request;
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await CustodialHttp.ErrorsAsync(response))[field].ShouldBe([message]);
    }

    [Test]
    public async Task EachRole_GetsItsAnswer()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        var customer = world.Customer.PublicId;
        await TaxProfileHttp.SetAsync(world.TenantAdmin.AccessToken, customer);

        foreach (var (token, expected) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized),
                     (system.AccessToken, HttpStatusCode.Forbidden),
                     (world.CustomerToken.AccessToken, HttpStatusCode.Forbidden),
                     (world.AdviserToken.AccessToken, HttpStatusCode.NoContent),
                     (world.TenantAdmin.AccessToken, HttpStatusCode.NoContent)
                 })
        {
            (await StoreAsync(token, customer)).StatusCode.ShouldBe(expected);
            (await RemoveAsync(token, customer)).StatusCode.ShouldBe(expected);
        }
    }

    [Test]
    public async Task ACustomerOfAnotherAdviser_OfAnotherTenant_OrUnknown_Is404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        await TaxProfileHttp.SetAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId);
        await ShouldBeNoContentAsync(StoreAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId));

        foreach (var (token, id) in new[]
                 {
                     (north.AdviserToken.AccessToken, north.OtherCustomer.PublicId),
                     (north.AdviserToken.AccessToken, north.Adviser.PublicId),
                     (south.TenantAdmin.AccessToken, north.Customer.PublicId),
                     (south.AdviserToken.AccessToken, north.Customer.PublicId),
                     (north.TenantAdmin.AccessToken, Guid.NewGuid())
                 })
        {
            (await StoreAsync(token, id, "49098576")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await RemoveAsync(token, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        Masked(await TaxProfileHttp.GetAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId)).ShouldBe("****1981");
    }

    /// <summary>R5, R6, R48: staff read the mask with who stored it; the Customer reads the mask.</summary>
    [Test]
    public async Task AStoredNumber_IsReadMasked_AndTheThreeAttributesStay()
    {
        var world = await NominatedWorld.CreateAsync();
        var (admin, adviser, customer) = (world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(admin, customer);
        var before = await TaxProfileHttp.GetAsync(admin, customer);
        before.TryGetProperty("irdNumber", out var none).ShouldBeTrue();
        none.ValueKind.ShouldBe(JsonValueKind.Null);
        var start = DateTimeOffset.UtcNow.AddSeconds(-1);

        await ShouldBeNoContentAsync(StoreAsync(adviser, customer, "035-901 981"));

        var stored = await TaxProfileHttp.GetAsync(admin, customer);
        var number = stored.GetProperty("irdNumber");
        number.EnumerateObject().Select(field => field.Name).ShouldBe(["masked", "storedBy", "storedAt"]);
        number.GetProperty("masked").GetString().ShouldBe("****1981");
        number.GetProperty("storedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        number.GetProperty("storedAt").GetDateTimeOffset().ShouldBeGreaterThan(start);
        foreach (var field in new[] { "taxResidency", "irdNumberHeld", "rwtRatePercent", "withholding", "updatedBy", "updatedAt", "fundTaxRate" })
            stored.GetProperty(field).GetRawText().ShouldBe(before.GetProperty(field).GetRawText(), field);

        var mine = (await TaxProfileHttp.GetMineAsync(world.CustomerToken.AccessToken)).GetProperty("irdNumber");
        (mine.GetProperty("masked").GetString(), mine.GetProperty("storedBy").ValueKind).ShouldBe(("****1981", JsonValueKind.Null));

        // R5: a repeat writes nothing.
        await ShouldBeNoContentAsync(StoreAsync(admin, customer));
        (await TaxProfileHttp.GetAsync(admin, customer)).GetRawText().ShouldBe(stored.GetRawText());

        await ShouldBeNoContentAsync(StoreAsync(admin, customer, "49098576"));
        var replaced = (await TaxProfileHttp.GetAsync(admin, customer)).GetProperty("irdNumber");
        (replaced.GetProperty("masked").GetString(), replaced.GetProperty("storedBy").GetProperty("name").GetString())
            .ShouldBe(("****8576", "Tess Admin"));

        await ShouldBeNoContentAsync(RemoveAsync(adviser, customer));
        await ShouldBeNoContentAsync(RemoveAsync(adviser, customer));
        (await TaxProfileHttp.GetAsync(admin, customer)).GetProperty("irdNumber").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("9125568")]
    [TestCase("136410133")]
    [TestCase("1364101320")]
    [TestCase("35.901.981")]
    public async Task WhatIsNoNumber_Is400_WithNoWordOfWhatWasSent(string? number)
    {
        var world = await NominatedWorld.CreateAsync();
        await TaxProfileHttp.SetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        await ShouldRefuseAsync(StoreAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, number), "IrdNumber", NotValid);
    }

    /// <summary>R4, R5: a number is stored only while the profile says that it is held; a profile that was never saved says not.</summary>
    [Test]
    public async Task ANumberThatIsNotHeld_Is400_AndARemoveIsNot()
    {
        var world = await NominatedWorld.CreateAsync();
        var (admin, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);

        await ShouldRefuseAsync(StoreAsync(admin, customer), "IrdNumber", NotHeld);
        await ShouldBeNoContentAsync(RemoveAsync(admin, customer));
        await TaxProfileHttp.SetAsync(admin, customer, irdNumberHeld: false, rwtRatePercent: null);
        await ShouldRefuseAsync(StoreAsync(admin, customer), "IrdNumber", NotHeld);

        (await TaxProfileHttp.GetAsync(admin, customer)).GetProperty("irdNumber").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase("tenantId", "TenantId")]
    [TestCase("customerId", "CustomerId")]
    [TestCase("id", "Id")]
    public async Task ABodyThatNamesWhoseNumberItIs_Is400(string field, string key)
    {
        var world = await NominatedWorld.CreateAsync();
        await TaxProfileHttp.SetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var response = await TaxProfileHttp.Send(
            HttpMethod.Put, Path(world.Customer.PublicId), world.TenantAdmin.AccessToken,
            new Dictionary<string, object?> { ["irdNumber"] = Number, [field] = Guid.NewGuid() });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldBe([key]);
    }

    /// <summary>R5: the profile cannot say "not held" over a stored number; and a form that was read before the number was stored is
    /// stale, so it cannot pass it either.</summary>
    [Test]
    public async Task AWriteOfTheProfile_CannotSayNotHeld_WhileANumberIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var (admin, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(admin, customer);
        var readBefore = (await TaxProfileHttp.GetAsync(admin, customer)).GetProperty("rowVersion").GetString();
        await ShouldBeNoContentAsync(StoreAsync(admin, customer));

        var stale = await TaxProfileHttp.PutAsync(admin, customer, TaxProfileHttp.Body(irdNumberHeld: false, rwtRatePercent: null, rowVersion: readBefore));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict, await stale.Content.ReadAsStringAsync());
        var rowVersion = (await TaxProfileHttp.GetAsync(admin, customer)).GetProperty("rowVersion").GetString();
        await ShouldRefuseAsync(
            TaxProfileHttp.PutAsync(admin, customer, TaxProfileHttp.Body(irdNumberHeld: false, rwtRatePercent: null, rowVersion: rowVersion)),
            "IrdNumberHeld", "Remove the stored IRD number first.");

        await TaxProfileHttp.SetAsync(admin, customer, "Overseas", rwtRatePercent: null);
        Masked(await TaxProfileHttp.GetAsync(admin, customer)).ShouldBe("****1981");
        await ShouldBeNoContentAsync(RemoveAsync(admin, customer));
        await TaxProfileHttp.SetAsync(admin, customer, irdNumberHeld: false, rwtRatePercent: null);
    }

    /// <summary>R5: no row version is asked for, so two writes at the same time both answer 204 and one of the numbers is stored.</summary>
    [Test]
    public async Task WritesAtTheSameTime_AllAnswer204_AndTheLastHolds()
    {
        var world = await NominatedWorld.CreateAsync();
        var (admin, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(admin, customer);

        var responses = await Task.WhenAll(new[] { Number, "49098576", "49091850", "136410132" }.Select(number => StoreAsync(admin, customer, number)));

        responses.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.NoContent);
        Masked(await TaxProfileHttp.GetAsync(admin, customer)).ShouldBeOneOf("****1981", "****8576", "****1850", "****0132");
    }

    /// <summary>R6: the host logs every request with its command, and none of the lines has the number, stored or refused.</summary>
    [Test]
    public async Task NoLogLine_HasANumber()
    {
        var world = await NominatedWorld.CreateAsync();
        var (admin, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await ShouldRefuseAsync(StoreAsync(admin, customer), "IrdNumber", NotHeld);
        await TaxProfileHttp.SetAsync(admin, customer);
        await ShouldBeNoContentAsync(StoreAsync(admin, customer));
        await ShouldRefuseAsync(StoreAsync(admin, customer, "136410133"), "IrdNumber", NotValid);
        await TaxProfileHttp.GetAsync(admin, customer);

        var lines = FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>().Lines;

        lines.ShouldContain(line => line.Contains("StoreCustomerIrdNumberCommand", StringComparison.Ordinal)
                                    && line.Contains(customer.ToString(), StringComparison.Ordinal));
        lines.ShouldAllBe(line => !line.Contains(Number, StringComparison.Ordinal) && !line.Contains("136410133", StringComparison.Ordinal));
    }

    private static string? Masked(JsonElement profile) => profile.GetProperty("irdNumber").GetProperty("masked").GetString();
}
