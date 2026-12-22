using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Portfolios.Queries.GetAccountPortfolioAssignments;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R40: the advice records and the advice links, read as a TenantAdmin of the demo firm reads them.
internal static class RichSeedAdviceRecordChecks
{
    internal static async Task Run_LeavesAnAdviceRecordInEachState_GivenByTheAdviserOfItsCustomer()
    {
        var records = await RecordsAsync();

        // Given and accepted, for the account that follows the portfolio, after the earlier advice that it replaces.
        var kept = records.Where(record => record.Decision is not null).ShouldHaveSingleItem();
        (kept.Status, kept.Decision!.Outcome).ShouldBe(("Given", nameof(AdviceOutcome.Accepted)));
        var keep = kept.Recommendations.ShouldHaveSingleItem();
        (keep.Action, keep.ProfileMatch).ShouldBe((nameof(AdviceAction.Keep), nameof(ProfileMatch.Named)));
        keep.Account.ShouldNotBeNull();
        var replaced = records.Where(record => record.ReplacedBy is not null).ShouldHaveSingleItem();
        replaced.Status.ShouldBe("Given");
        (replaced.ReplacedBy!.Id, kept.Replaces?.Id).ShouldBe((kept.Id, replaced.Id));

        // In preparation, with a departure and no reason yet: the one thing it lacks.
        var open = records.Where(record => record.Status == nameof(AdviceRecordStatus.InPreparation)).ShouldHaveSingleItem();
        open.Missing.ShouldBeEmpty();
        var unexplained = open.Recommendations.ShouldHaveSingleItem();
        unexplained.ProfileMatch.ShouldBe(nameof(ProfileMatch.NotNamed));
        unexplained.Missing.ShouldBe(["DepartureReason"]);

        // Given with a departure and its reason, with no decision.
        var departure = records
            .Where(record => record.Status == "Given" && record.Recommendations.Any(row => row.ProfileMatch == nameof(ProfileMatch.NotNamed)))
            .ShouldHaveSingleItem();
        departure.Decision.ShouldBeNull();
        departure.Recommendations.ShouldHaveSingleItem().DepartureReason.ShouldNotBeNullOrWhiteSpace();
        departure.Recommendations[0].Goals.ShouldHaveSingleItem().Name.ShouldNotBeNullOrWhiteSpace();

        records.Where(record => record.Withdrawn is not null).ShouldHaveSingleItem().Status.ShouldBe("Withdrawn");
        records.Count.ShouldBe(5);
        records.Where(record => record.Given is not null).ShouldAllBe(record => record.Given!.By.Id == record.Given.Adviser.Id);
    }

    internal static async Task Run_LinksOneAssignmentToItsAdvice_AndLeavesOneWithANote_AndTheOthersWithNone()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await db.AccountPortfolioAssignments.AsNoTracking()
            .Where(row => row.Status == AssignmentStatus.Active && RichSeedTradingChecks.RichCustodial(db).Contains(row.AccountId))
            .Select(row => db.Accounts.Where(account => account.Id == row.AccountId).Select(account => account.PublicId).Single())
            .ToListAsync();
        var advice = new List<(string Status, string? Record, string? Note)>();
        foreach (var account in accounts)
        {
            var line = (await SendAsync(new GetAccountPortfolioAssignmentsQuery(account))).ShouldHaveSingleItem();
            var link = line.Advice.ShouldNotBeNull();
            advice.Add((link.Status, link.AdviceRecord?.Title, link.Note));
        }

        advice.Where(line => line.Record is not null).ShouldHaveSingleItem().Status.ShouldBe("Follows");
        var noted = advice.Where(line => line.Note is not null).ShouldHaveSingleItem();
        (noted.Status, noted.Note).ShouldBe(("NoAdvice", RichSeedAdviceRecords.AssignmentNote));
        advice.Count(line => line is { Status: "NoAdvice", Note: null }).ShouldBe(accounts.Count - 2);
        // No assignment of any other seed has a link, and no seeded Tenant asks for one.
        (await db.AssignmentAdviceLinks.CountAsync()).ShouldBe(2);
        (await db.Tenants.AsNoTracking().AnyAsync(tenant => tenant.AssignmentNeedsAdvice)).ShouldBeFalse();
    }

    internal static async Task<(int Records, int Links)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.AdviceRecords.CountAsync(), await db.AssignmentAdviceLinks.CountAsync());
    }

    private static async Task<List<AdviceRecordDto>> RecordsAsync()
    {
        var lines = await SendAsync(new GetAdviceRecordsQuery(PageSize: 100));
        var records = new List<AdviceRecordDto>();
        foreach (var line in lines.Items)
        {
            records.Add(await SendAsync(new GetCustomerAdviceRecordQuery(line.Customer.Id, line.Id)));
        }

        return records;
    }

    private static async Task<T> SendAsync<T>(MediatR.IRequest<T> request)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantAdmin = await db.DomainUsers.AsNoTracking()
            .Where(user => user.Email == DevelopmentIdentitySeeder.TenantAdminEmail)
            .Select(user => user.PublicId)
            .SingleAsync();
        return await scope.ServiceProvider.GetRequiredService<IRichSeedActor>().SendAsync(tenantAdmin, request, CancellationToken.None);
    }
}
