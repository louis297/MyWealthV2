using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.FactFinds.FactFindHttp;

namespace MyWealthV2.Application.FunctionalTests.FactFinds;

/// <summary>Advice-records R28, R41, fact-finds R34: a write after a version was kept, and the two reads of a version by its
/// number. The version is kept straight in the database; that a give keeps it is with the advice records.</summary>
[Parallelizable]
public class FactFindVersionTests : TestBase
{
    private static readonly DateTimeOffset KeptAt = new(2026, 12, 23, 3, 12, 0, TimeSpan.Zero);

    [Test]
    public async Task TheReads_SayThatTheWorkingVersionIsKept()
    {
        var (world, before) = await KeptAsync();

        var staff = await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        foreach (var item in new[] { staff, mine })
        {
            item.GetProperty("version").GetInt32().ShouldBe(1);
            item.GetProperty("kept").GetBoolean().ShouldBeTrue();
            Versions(item).ShouldBe([(1, KeptAt)]);
        }

        staff.GetProperty("goals").GetRawText().ShouldBe(before.GetProperty("goals").GetRawText());
    }

    [Test]
    public async Task TheNextWrite_StartsVersion2_AndVersion1ReadsAsItWas()
    {
        var (world, before) = await KeptAsync();
        var token = world.AdviserToken.AccessToken;
        var kept = await GetAsync(token, world.Customer.PublicId);
        var goal = GoalsOf(kept)[0].Id;

        var after = await SaveAsync(token, world.Customer.PublicId, GoalsBody(RowVersionOf(kept), Goal("Retire at 60", goal)));

        after.GetProperty("version").GetInt32().ShouldBe(2);
        after.GetProperty("kept").GetBoolean().ShouldBeFalse();
        Versions(after).ShouldBe([(2, null), (1, KeptAt)]);
        GoalsOf(after).ShouldBe([(goal, "Retire at 60")]);
        Missing(after).ShouldBe(["FinancialSituation", "Needs"]);

        var first = await ReadAsync(await Send(HttpMethod.Get, VersionPath(world.Customer.PublicId, 1), token));
        first.EnumerateObject().Select(property => property.Name).ShouldBe(
        [
            "version", "situation", "needs", "experience", "goals", "missing", "totals", "updatedBy", "updatedAt", "kept",
            "versions"
        ]);
        foreach (var field in new[] { "version", "situation", "needs", "experience", "goals", "missing", "totals", "updatedBy", "updatedAt" })
        {
            first.GetProperty(field).GetRawText().ShouldBe(before.GetProperty(field).GetRawText(), field);
        }

        first.GetProperty("kept").GetBoolean().ShouldBeTrue();
        Versions(first).ShouldBe([(2, null), (1, KeptAt)]);
        var second = await ReadAsync(await Send(HttpMethod.Get, VersionPath(world.Customer.PublicId, 2), token));
        second.GetProperty("kept").GetBoolean().ShouldBeFalse();
        GoalsOf(second).ShouldBe([(goal, "Retire at 60")]);

        // The version started by a write is an ordinary working version: a write replaces it.
        var third = await SaveAsync(token, world.Customer.PublicId, FullBody(RowVersionOf(after)));
        Versions(third).ShouldBe([(2, null), (1, KeptAt)]);
    }

    [Test]
    public async Task ACustomer_ReadsAVersionOfTheirOwn_WithoutWhoWroteIt()
    {
        var (world, _) = await KeptAsync();

        var mine = await ReadAsync(await Send(HttpMethod.Get, MyVersionPath(1), world.CustomerToken.AccessToken));

        mine.EnumerateObject().Select(property => property.Name).ShouldBe(
        [
            "version", "situation", "needs", "experience", "goals", "missing", "totals", "updatedAt", "kept", "versions"
        ]);
        GoalsOf(mine).Length.ShouldBe(2);
        mine.GetRawText().ShouldNotContain(world.Adviser.Name);
        await ShouldBe404(MyVersionPath(1), world.OtherCustomerToken.AccessToken, world.AdviserToken.AccessToken, world.TenantAdmin.AccessToken);
        await ShouldBe404(MyVersionPath(2), world.CustomerToken.AccessToken);
    }

    [Test]
    public async Task TheStaffRead_HasTheScopeOfTheCustomer()
    {
        var (world, _) = await KeptAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        await SaveAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, FullBody());
        var path = VersionPath(world.Customer.PublicId, 1);

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer })
        {
            (await Send(HttpMethod.Get, path, token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await ShouldBe404(path, south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken);
        await ShouldBe404(VersionPath(world.OtherCustomer.PublicId, 1), world.AdviserToken.AccessToken);
        await ShouldBe404(VersionPath(world.Customer.PublicId, 2), world.AdviserToken.AccessToken);
        await ShouldBe404(VersionPath(world.Customer.PublicId, 0), world.AdviserToken.AccessToken);
        (await Send(HttpMethod.Get, path, world.CustomerToken.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, path, (await AccountHttp.SignInSystemAdmin()).AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, path, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Get, MyVersionPath(1), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task ShouldBe404(string path, params string[] tokens)
    {
        foreach (var token in tokens)
        {
            var response = await Send(HttpMethod.Get, path, token);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await response.Content.ReadAsStringAsync()).ShouldContain("Fact find");
        }
    }

    /// <summary>A Customer whose version 1 is kept, and the item the staff read before that.</summary>
    private static async Task<(NominatedWorld World, JsonElement Before)> KeptAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var before = await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, FullBody());
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var factFind = await db.FactFinds.IgnoreQueryFilters().Include(row => row.Versions)
            .SingleAsync(row => row.CustomerId == world.Customer.Id);
        factFind.Keep(KeptAt);
        await db.SaveChangesAsync();
        return (world, before);
    }
}
