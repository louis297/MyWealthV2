using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.Accounts;

/// <summary>
/// accounts-list-filters: the Customer's name on the account item, the search by it, the <c>status</c> filter and the
/// complete order of the list. The world is the worked example of §1.1.
/// </summary>
[Parallelizable]
public class AccountsListFiltersTests : TestBase
{
    [Test]
    public async Task Item_CarriesCustomerName_OnListAndGet_ForEveryCaller()
    {
        var world = await World.CreateAsync();

        var list = await ReadItemsAsync("/accounts", world.Admin.AccessToken);
        list.Select(item => (item.Name, item.CustomerName)).ShouldBe([
            ("ASX shares", "Jack Harris"),
            ("ASX shares", "Raj Patel"),
            ("Everyday account", "Mia Robinson"),
            ("Harris family trust", "Mia Robinson"),
            ("Old savings", "Jack Harris"),
        ], ignoreOrder: true);

        (await ReadItemAsync($"/accounts/{world.OldSavings}", world.Ana.AccessToken)).CustomerName.ShouldBe("Jack Harris");
        (await ReadItemsAsync("/accounts", world.Ana.AccessToken)).Select(item => item.CustomerName).Distinct()
            .ShouldBe(["Jack Harris", "Mia Robinson"], ignoreOrder: true);

        var systemAdmin = await AccountHttp.SignInSystemAdmin();
        (await ReadItemAsync($"/accounts/{world.RajShares}", systemAdmin.AccessToken)).CustomerName.ShouldBe("Raj Patel");
        (await ReadItemsAsync($"/accounts?tenantId={world.North.PublicId}", systemAdmin.AccessToken))
            .Single(item => item.Id == world.Everyday).CustomerName.ShouldBe("Mia Robinson");

        var jack = await TestApp.IssueAccessTokenAsync(world.Jack);
        (await ReadItemsAsync("/accounts", jack.AccessToken)).Select(item => item.CustomerName).Distinct()
            .ShouldBe(["Jack Harris"]);
        (await ReadItemAsync($"/accounts/{world.JackShares}", jack.AccessToken)).CustomerName.ShouldBe("Jack Harris");
    }

    [Test]
    public async Task CustomerName_IsReadAtTheRead_AfterARename_AndForADisabledCustomer()
    {
        var world = await World.CreateAsync();

        await WithDbAsync(async db =>
        {
            var mia = await db.Set<User>().SingleAsync(row => row.PublicId == world.Mia.PublicId);
            mia.ChangeName("Mia Robinson-Ward");
        });

        (await ReadItemAsync($"/accounts/{world.Everyday}", world.Admin.AccessToken)).CustomerName
            .ShouldBe("Mia Robinson-Ward");
        (await ReadItemsAsync("/accounts", world.Admin.AccessToken)).Single(item => item.Id == world.Trust).CustomerName
            .ShouldBe("Mia Robinson-Ward");

        await WithDbAsync(async db =>
        {
            var raj = await db.Set<User>().SingleAsync(row => row.PublicId == world.Raj.PublicId);
            raj.Disable();
        });

        (await ReadItemAsync($"/accounts/{world.RajShares}", world.Admin.AccessToken)).CustomerName.ShouldBe("Raj Patel");
        (await ReadItemsAsync("/accounts", world.Admin.AccessToken)).Single(item => item.Id == world.RajShares).CustomerName
            .ShouldBe("Raj Patel");
    }

    private sealed record Item(Guid Id, string Name, string? CustomerName, string Status);

    private static async Task<List<Item>> ReadItemsAsync(string path, string accessToken)
    {
        var response = await AccountHttp.Send(HttpMethod.Get, path, accessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("items").EnumerateArray().Select(ToItem).ToList();
    }

    private static async Task<Item> ReadItemAsync(string path, string accessToken)
    {
        var response = await AccountHttp.Send(HttpMethod.Get, path, accessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return ToItem(json.RootElement);
    }

    private static Item ToItem(JsonElement item) => new(
        item.GetProperty("id").GetGuid(),
        item.GetProperty("name").GetString()!,
        item.TryGetProperty("customerName", out var name) ? name.GetString() : null,
        item.GetProperty("status").GetString()!);

    private static async Task WithDbAsync(Func<ApplicationDbContext, Task> change)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await change(db);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// §1.1: Tenant North with the Advisers Ana (Jack Harris, Mia Robinson) and Ben (Raj Patel), and a TenantAdmin;
    /// Tenant South with a Customer also named Jack Harris. Old savings is Closed.
    /// </summary>
    private sealed record World(
        Tenant North,
        TokenResponse Admin,
        TokenResponse Ana,
        TokenResponse South,
        User Jack,
        User Mia,
        User Raj,
        Guid JackShares,
        Guid RajShares,
        Guid Everyday,
        Guid Trust,
        Guid OldSavings,
        Guid SouthShares)
    {
        public static async Task<World> CreateAsync()
        {
            var north = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
            await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess Admin", "tess@north.example", "Password1!", north.Id);
            var ana = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ana Adviser", "ana@north.example", "Password1!", north.Id);
            var ben = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ben Adviser", "ben@north.example", "Password1!", north.Id);
            var jack = await TestApp.CreatePersonAsync(
                UserRole.Customer, "Jack Harris", "jack@north.example", "Password1!", north.Id, ana.Id);
            var mia = await TestApp.CreatePersonAsync(
                UserRole.Customer, "Mia Robinson", "mia@north.example", "Password1!", north.Id, ana.Id);
            var raj = await TestApp.CreatePersonAsync(
                UserRole.Customer, "Raj Patel", "raj@north.example", "Password1!", north.Id, ben.Id);
            var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@north.example", "Password1!", "north-advisory");
            var anaTokens = await FunctionalTestSetup.Oidc.SignInAsync("ana@north.example", "Password1!", "north-advisory");

            var token = admin.AccessToken;
            var oldSavings = await AccountHttp.OpenAccountAsync(token, jack.PublicId, "Old savings", "Bank");
            var everyday = await AccountHttp.OpenAccountAsync(token, mia.PublicId, "Everyday account", "Bank");
            var rajShares = await AccountHttp.OpenAccountAsync(token, raj.PublicId, "ASX shares", "Brokerage");
            var trust = await AccountHttp.OpenAccountAsync(token, mia.PublicId, "Harris family trust", "Other");
            var jackShares = await AccountHttp.OpenAccountAsync(token, jack.PublicId, "ASX shares", "Brokerage");
            await CloseAsync(oldSavings);

            var south = await TestApp.CreateTenantAsync("South Co", "south-co");
            await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Sam Admin", "sam@south.example", "Password1!", south.Id);
            var southAdviser = await TestApp.CreatePersonAsync(
                UserRole.Adviser, "Sid Adviser", "sid@south.example", "Password1!", south.Id);
            var southJack = await TestApp.CreatePersonAsync(
                UserRole.Customer, "Jack Harris", "jack@south.example", "Password1!", south.Id, southAdviser.Id);
            var southTokens = await FunctionalTestSetup.Oidc.SignInAsync("sam@south.example", "Password1!", "south-co");
            var southShares = await AccountHttp.OpenAccountAsync(
                southTokens.AccessToken, southJack.PublicId, "ASX shares", "Brokerage");

            return new World(
                north, admin, anaTokens, southTokens, jack, mia, raj,
                jackShares, rajShares, everyday, trust, oldSavings, southShares);
        }

        private static async Task CloseAsync(Guid publicId)
        {
            await WithDbAsync(async db =>
            {
                var account = await db.Accounts.SingleAsync(row => row.PublicId == publicId);
                account.Close();
            });
        }
    }
}
