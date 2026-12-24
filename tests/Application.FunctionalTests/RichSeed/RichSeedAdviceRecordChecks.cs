using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.FactFinds;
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

    // goal-projections R40: both are of the one Customer of these records whose fact find names goals.
    internal static async Task Run_KeepsAProjectionOnTheGivenDeparture_AndWorksOneOutOnTheRecordInPreparation()
    {
        var records = (await RecordsAsync()).Where(record => record.Projections.Count > 0).ToList();
        var lines = (await SendAsync(new GetAdviceRecordsQuery(PageSize: 100))).Items;
        Guid CustomerOf(AdviceRecordDto record) => lines.Single(line => line.Id == record.Id).Customer.Id;

        var given = records.Where(record => record.Status == "Given").ShouldHaveSingleItem();
        given.Recommendations.ShouldHaveSingleItem().ProfileMatch.ShouldBe(nameof(ProfileMatch.NotNamed));
        var retirement = given.Projections.ShouldHaveSingleItem();
        (retirement.Goal.Name, retirement.ReturnProfile, retirement.SpendingYears).ShouldBe(("Retire at 65", "Balanced", 25));
        var account = retirement.Accounts.ShouldHaveSingleItem();
        account.Value.ShouldBeGreaterThan(0m);
        var factFind = await SendAsync(new GetCustomerFactFindQuery(CustomerOf(given)));
        retirement.ContributionPerYear.ShouldBe(factFind.Situation!.SavingsPerYear!.Amount);
        var kept = retirement.Result.ShouldNotBeNull();
        kept.StartingAmount.ShouldBe(account.Value);
        kept.Projected.ShouldBeGreaterThan(0m);
        kept.Weekly.ShouldNotBeNull().ShouldBeGreaterThan(0m);

        var open = records.Where(record => record.Status == nameof(AdviceRecordStatus.InPreparation)).ShouldHaveSingleItem();
        CustomerOf(open).ShouldBe(CustomerOf(given));
        var travel = open.Projections.ShouldHaveSingleItem();
        travel.Missing.ShouldBeEmpty();
        (travel.Goal.Name, travel.OtherAmount, travel.SpendingYears).ShouldBe(("A year of travel", 25_000m, null));
        travel.Accounts.ShouldBeEmpty();
        var now = travel.Result.ShouldNotBeNull();
        (now.Comparison, now.Weekly).ShouldBe((nameof(ProjectionComparison.Short), null));

        records.Count.ShouldBe(2);
        // Every seeded Tenant keeps the starting assumptions.
        (kept.Assumptions.Version, now.Assumptions.Version).ShouldBe((1, 1));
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

    // advice-review R49: the review state of the two Customers whose advice is in force.
    internal static async Task Run_LeavesOneReviewReasonOpenAfterAChangedFactFind_AndOneClosedWithNoNewAdvice()
    {
        var records = await RecordsAsync();
        var customers = (await SendAsync(new GetAdviceRecordsQuery(PageSize: 100))).Items.ToDictionary(line => line.Id, line => line.Customer.Id);
        var reasons = (await SendAsync(new GetAdviceReviewReasonsQuery(PageSize: 100))).Items;
        reasons.Count.ShouldBe(2);

        // The departure that waits for a decision: its Customer told the firm more after it was given.
        var departure = records.Single(record => record.Status == "Given" && record.Projections.Count > 0);
        var open = reasons.Where(reason => reason.Status == nameof(AdviceReviewReasonStatus.Open)).ShouldHaveSingleItem();
        (open.Kind, open.AdviceRecord?.Id, open.Customer.Id)
            .ShouldBe((nameof(AdviceReviewReasonKind.FactFindChanged), departure.Id, customers[departure.Id]));
        var factFind = await SendAsync(new GetCustomerFactFindQuery(open.Customer.Id));
        (factFind.Version, factFind.Kept).ShouldBe((2, false));
        var adviceRestsOn = await SendAsync(new GetCustomerFactFindVersionQuery(open.Customer.Id, 1));
        factFind.Situation!.Lines.Count.ShouldBe(adviceRestsOn.Situation!.Lines.Count + 1);
        factFind.Goals!.Items.Select(goal => goal.Id).ShouldBe(adviceRestsOn.Goals!.Items.Select(goal => goal.Id));

        // The advice to keep: looked at again, with nothing new to say.
        var keep = records.Single(record => record.Decision is not null);
        var closed = reasons.Where(reason => reason.Status == nameof(AdviceReviewReasonStatus.Closed)).ShouldHaveSingleItem();
        (closed.Kind, closed.Customer.Id, closed.Note, closed.Closed?.How).ShouldBe(
            (nameof(AdviceReviewReasonKind.RaisedByPerson), customers[keep.Id], RichSeedAdviceRecords.ReviewReasonNote, nameof(AdviceReviewClosedHow.Decision)));
        var decision = (await SendAsync(new GetNoNewAdviceDecisionsQuery(closed.Customer.Id))).Items.ShouldHaveSingleItem();
        (decision.Note, decision.FactFindVersion, decision.By.Id)
            .ShouldBe((RichSeedAdviceRecords.NoNewAdviceNote, (int?)null, closed.RaisedBy!.Id));
        decision.Reasons.ShouldBe([closed.Id]);
        (await SendAsync(new GetAdviceReviewQuery(closed.Customer.Id))).Due.ShouldBeFalse();
    }

    internal static async Task<(int Records, int Links, int ReviewReasons, int ReviewDecisions, int FactFindVersions)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (
            await db.AdviceRecords.CountAsync(),
            await db.AssignmentAdviceLinks.CountAsync(),
            await db.AdviceReviewReasons.CountAsync(),
            await db.AdviceReviewDecisions.CountAsync(),
            await db.FactFinds.SelectMany(row => row.Versions).CountAsync());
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

    /// <summary>Sends a read as the TenantAdmin of the demo firm.</summary>
    internal static async Task<T> SendAsync<T>(MediatR.IRequest<T> request)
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
