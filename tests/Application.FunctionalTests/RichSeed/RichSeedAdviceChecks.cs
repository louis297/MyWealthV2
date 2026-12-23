using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R39: the fact finds and the risk profile assessments of the Customers of the Custodial accounts.
internal static class RichSeedAdviceChecks
{
    private static readonly RichSeedSettings Settings = RichSeedWholeRunTests.Settings;

    internal static async Task Run_GivesTheCustomersOfTheCustodialAccountsAFactFind_WrittenByTheirAdviser()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customers = await CustomersAsync(db);
        var states = new List<string>();
        foreach (var customer in customers)
        {
            var stored = await db.FactFinds.AsNoTracking()
                .Include(row => row.Versions).ThenInclude(version => version.Lines)
                .Include(row => row.Versions).ThenInclude(version => version.Goals)
                .AsSplitQuery()
                .SingleOrDefaultAsync(row => row.CustomerId == customer.Id);
            if (stored is null)
            {
                states.Add("None");
                continue;
            }

            // A second version is that of advice-review R49, which RichSeedAdviceRecordChecks reads.
            var version = stored.Versions.Single(row => row.Number == 1);
            version.UpdatedByUserId.ShouldBe(customer.AdviserId!.Value);
            version.Lines.Count.ShouldBeInRange(3, 6);
            version.Lines.ShouldAllBe(line => line.Currency == "NZD");
            version.SavingsPerYearCurrency.ShouldBe("NZD");
            states.Add(string.Join(",", version.Missing()) is { Length: > 0 } missing ? missing : "Complete");
        }

        states.Count(state => state == "None").ShouldBe(1);
        states.Count(state => state == nameof(FactFindPart.Goals)).ShouldBe(1);
        states.Count(state => state == "Complete").ShouldBe(customers.Count - 2);
    }

    internal static async Task Run_GivesThemAssessments_OneSetLower_OneAboveItsCeiling_AndOneWithdrawn()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customers = await CustomersAsync(db);
        var states = new List<string>();
        foreach (var customer in customers)
        {
            var assessments = await db.RiskProfileAssessments.AsNoTracking()
                .Include(row => row.Profile).Include(row => row.WorkedOutProfile).Include(row => row.Ceiling)
                .Where(row => row.CustomerId == customer.Id)
                .OrderBy(row => row.StatedOn)
                .ToListAsync();
            assessments.ShouldNotBeEmpty();
            assessments.ShouldAllBe(row => row.RecordedByUserId == customer.AdviserId);
            states.Add(string.Join(",", assessments.Select(State)));
        }

        states.Count(state => state == "Withdrawn").ShouldBe(1);
        states.Count(state => state == "WorkedOut,Lower").ShouldBe(1);
        states.Count(state => state == "AboveCeiling").ShouldBe(1);
        states.Count(state => state == "WorkedOut").ShouldBe(customers.Count - 3);
    }

    internal static async Task<(int FactFinds, int Assessments)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.FactFinds.CountAsync(), await db.RiskProfileAssessments.CountAsync());
    }

    private static string State(RiskProfileAssessment assessment) =>
        assessment.IsWithdrawn ? "Withdrawn"
        : assessment.AboveCeiling() ? "AboveCeiling"
        : assessment.Departure() == RiskProfileDeparture.None ? "WorkedOut"
        : assessment.Departure().ToString();

    private static async Task<List<User>> CustomersAsync(ApplicationDbContext db)
    {
        var emails = RichSeedAdvice.Plan(Settings, RichSeedPeople.Plan(Settings), DateOnly.FromDateTime(DateTime.UtcNow))
            .Select(planned => planned.Customer.Email)
            .ToList();
        emails.ShouldNotBeEmpty();
        return await db.DomainUsers.AsNoTracking().Where(person => emails.Contains(person.Email)).ToListAsync();
    }
}
