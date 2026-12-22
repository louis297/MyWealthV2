using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.FactFinds;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.FactFinds.FactFindHttp;

namespace MyWealthV2.Application.FunctionalTests.FactFinds;

/// <summary>Fact-finds R1, R19, R21, R23, R24: the staff read of a fact find.</summary>
[Parallelizable]
public class GetCustomerFactFindTests : TestBase
{
    private static readonly DateOnly Day = new(2026, 12, 23);

    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        (await Send(HttpMethod.Get, Path(Guid.NewGuid()), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ASystemAdmin_AndACustomer_Get403()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await Send(HttpMethod.Get, Path(world.Customer.PublicId), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task ACustomerWithNoFactFind_ReadsAsTheEmptyItem_ForEachRoleThatReads()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer })
        {
            ShouldBeEmptyItem(await GetAsync(token, world.Customer.PublicId));
        }
    }

    [Test]
    public async Task AStoredFactFind_ReadsInFull_ForEachRoleThatReads()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var at = new DateTimeOffset(2026, 12, 23, 1, 20, 0, TimeSpan.Zero);
        var goalId = await StoreAsync(world.Customer, world.Adviser, at);

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer })
        {
            var item = await GetAsync(token, world.Customer.PublicId);

            item.EnumerateObject().Select(property => property.Name).Where(name => name != "netWorth").ShouldBe(
            [
                "version", "situation", "needs", "experience", "goals", "missing", "totals", "updatedBy", "updatedAt",
                "rowVersion", "kept", "versions"
            ]);
            item.GetProperty("version").GetInt32().ShouldBe(1);
            item.GetProperty("kept").GetBoolean().ShouldBeFalse();
            Versions(item).ShouldBe([(1, null)]);
            var situation = item.GetProperty("situation");
            situation.GetProperty("statedOn").GetString().ShouldBe("2026-12-23");
            situation.GetProperty("lines").EnumerateArray()
                .Select(line => (
                    line.GetProperty("kind").GetString(),
                    line.GetProperty("name").GetString(),
                    line.GetProperty("amount").GetDecimal(),
                    line.GetProperty("currency").GetString()))
                .ShouldBe([("Income", "Salary", 95000m, "NZD"), ("Debt", "Mortgage", 420000m, "NZD")]);
            situation.GetProperty("savingsPerYear").GetProperty("amount").GetDecimal().ShouldBe(6000m);
            situation.GetProperty("savingsPerYear").GetProperty("currency").GetString().ShouldBe("NZD");
            situation.GetProperty("note").GetString().ShouldBe(Note);
            item.GetProperty("needs").ValueKind.ShouldBe(JsonValueKind.Null);
            item.GetProperty("experience").GetProperty("statedOn").GetString().ShouldBe("2026-12-22");
            item.GetProperty("experience").GetProperty("text").GetString().ShouldBe(Experience);
            item.GetProperty("goals").GetProperty("statedOn").GetString().ShouldBe("2026-12-23");
            var goal = item.GetProperty("goals").GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
            goal.GetProperty("id").GetGuid().ShouldBe(goalId);
            goal.GetProperty("name").GetString().ShouldBe(GoalName);
            goal.GetProperty("amount").ValueKind.ShouldBe(JsonValueKind.Null);
            goal.GetProperty("targetDate").GetString().ShouldBe("2051-06-30");
            goal.GetProperty("importance").GetString().ShouldBe("Essential");
            Missing(item).ShouldBe(["Needs"]);
            Totals(item).ShouldBe([("NZD", 95000m, 0m, 0m, 420000m)]);
            item.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
            item.GetProperty("updatedBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
            item.GetProperty("updatedAt").GetDateTimeOffset().ShouldBe(at);
            RowVersionOf(item).ShouldNotBeNullOrEmpty();
        }
    }

    [Test]
    public async Task ATenantAdmin_ReadsAnyCustomerOfTheTenant()
    {
        var world = await NominatedWorld.CreateAsync();

        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId));
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AnIdThatIsNotACustomer_AndAnUnknownId_Return404()
    {
        var world = await NominatedWorld.CreateAsync();

        foreach (var id in new[] { world.OtherCustomer.PublicId, world.Adviser.PublicId, Guid.NewGuid() })
        {
            (await Send(HttpMethod.Get, Path(id), world.AdviserToken.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsCustomer_Returns404_ForATenantAdminAndAnOfficer()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        await StoreAsync(south.Customer, south.Adviser, DateTimeOffset.UtcNow);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        foreach (var token in new[] { world.TenantAdmin.AccessToken, officer })
        {
            (await Send(HttpMethod.Get, Path(south.Customer.PublicId), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await GetAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId)).GetProperty("version").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task ADisabledTenant_Returns403()
    {
        var world = await NominatedWorld.CreateAsync();
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        (await Send(HttpMethod.Get, Path(world.Customer.PublicId), world.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>Stores a fact find with no needs straight in the database, through the domain types; returns the id of its
    /// goal.</summary>
    private static async Task<Guid> StoreAsync(User customer, User writer, DateTimeOffset at)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var factFind = FactFind.Open(customer.TenantId!.Value, customer.Id, writer.Id, at);
        factFind.Record(
            new FactFindContent(
                new FactFindSituation(
                    Day,
                    [
                        new FactFindLineEntry(FactFindLineKind.Income, "Salary", 95000m, "NZD"),
                        new FactFindLineEntry(FactFindLineKind.Debt, "Mortgage", 420000m, "NZD")
                    ],
                    new FactFindAmount(6000m, "NZD"),
                    Note),
                null,
                new FactFindText(Day.AddDays(-1), Experience),
                new FactFindGoals(
                    Day, [new FactFindGoalEntry(null, GoalName, null, new DateOnly(2051, 6, 30), GoalImportance.Essential)])),
            writer.Id,
            at);
        factFind.CreatedBy = "test";
        factFind.WorkingVersion.CreatedBy = "test";
        factFind.Goals[0].CreatedBy = "test";
        db.FactFinds.Add(factFind);
        await db.SaveChangesAsync();
        return factFind.Goals[0].PublicId;
    }
}
