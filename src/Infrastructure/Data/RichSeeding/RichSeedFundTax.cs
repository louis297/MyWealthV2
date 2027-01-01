using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Application.Users.Commands.CreateCustomer;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-seed-fund-tax (docs/features/rich-seed-fund-tax.md): the tax, a pricing error, the fund update and the limits of the fund of
/// <see cref="RichSeedManagedFund"/>, through the commands and by the people the flows name (rich-demo-seed R24). What a run stores is
/// written by the runs of <see cref="RichSeedClose"/>. Every person, number and text is invented and says so, and every IRD number is an
/// example that Inland Revenue publishes.
/// </summary>
public static class RichSeedFundTax
{
    /// <summary>R4: the twenty Customers, created by the demo TenantAdmin with <paramref name="password"/>, each with an approved due
    /// diligence record, before their accounts are opened.</summary>
    public static async Task InvestorsAsync(
        IServiceProvider services, RichSeedSettings settings, RichSeedPeopleDirectory directory, string password, CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        foreach (var customer in RichSeedFundTaxPlan.Investors.Select(investor => investor.Customer))
        {
            directory.Add(customer.Email, await actor.SendAsync(directory[DevelopmentIdentitySeeder.TenantAdminEmail], new CreateCustomerCommand
            {
                Name = customer.Name,
                Email = customer.Email,
                Password = password,
                AdviserId = directory[customer.AdviserEmail]
            }, cancellationToken));
            await RichSeedDueDiligence.ApproveAsync(services, settings, directory, customer, cancellationToken);
        }
    }

    /// <summary>R11: the first target mix, by the demo TenantAdmin. Before the runs: the check of a day stores the ranges it read.</summary>
    public static Task TargetMixAsync(
        IServiceProvider services, RichSeedManagedFund.SeededFund fund, RichSeedPeopleDirectory directory, CancellationToken cancellationToken) =>
        services.GetRequiredService<IRichSeedActor>().SendAsync(
            directory[DevelopmentIdentitySeeder.TenantAdminEmail],
            new AddFundTargetInvestmentMixCommand
            {
                FundId = fund.Id,
                Rows = [.. RichSeedFundTaxPlan.TargetMix.Select(row => new TargetInvestmentMixRowBody(row.Category.ToString(), row.Percent, row.Min, row.Max))]
            },
            cancellationToken);

    /// <summary>R14: releases a quarter that a run held, as the demo TenantAdmin. No run of the seed is expected to hold one.</summary>
    public static async Task ReleaseHeldQuarterAsync(
        IServiceProvider services, RichSeedPeopleDirectory directory, CancellationToken cancellationToken)
    {
        FundTaxQuarter? held;
        Guid fundId;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            held = await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.Status == FundTaxQuarterStatus.Held
                              && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
                .OrderBy(row => row.To).FirstOrDefaultAsync(cancellationToken);
            if (held is null)
            {
                return;
            }

            fundId = await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.Id == held.ManagedFundId).Select(row => row.PublicId)
                .SingleAsync(cancellationToken);
        }

        await services.GetRequiredService<IRichSeedActor>().SendAsync(
            directory[DevelopmentIdentitySeeder.TenantAdminEmail],
            new ReleaseFundTaxQuarterCommand
            {
                FundId = fundId, QuarterId = held.PublicId, Reason = RichSeedClose.Note, RowVersion = Convert.ToBase64String(held.RowVersion)
            },
            cancellationToken);
    }

    /// <summary>R14: the income of every day that was valued is attributed. When it is not, the income of the day after waits for something
    /// the seed did not foresee, and the steps after the runs would fail without saying why.</summary>
    public static async Task EnsureAttributedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Name == RichSeedManagedFund.Name
                          && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(row => new { row.StartDate, row.ValuedThrough, row.AttributedThrough })
            .SingleAsync(cancellationToken);
        if (fund.AttributedThrough is null || fund.AttributedThrough != fund.ValuedThrough)
        {
            var waiting = fund.AttributedThrough?.AddDays(1) ?? fund.StartDate;
            throw new InvalidOperationException(
                FormattableString.Invariant($"The income of the managed fund waits at {waiting:yyyy-MM-dd}, and the fund is valued through {fund.ValuedThrough:yyyy-MM-dd}."));
        }
    }

    /// <summary>R8 to R10: the IRD number of the fund, by the demo TenantAdmin, and the tax details of its unit holders, each by the
    /// Customer's Adviser. Before the runs: a fund tax quarter reads the profiles and the notices once, when it is worked out.</summary>
    public static async Task TaxDetailsAsync(
        IServiceProvider services, SeedWindow window, PeoplePlan people, RichSeedManagedFund.SeededFund fund, RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var start = RichSeedManagedFund.StartDay(window.RunDay);
        await actor.SendAsync(directory[DevelopmentIdentitySeeder.TenantAdminEmail], new SetFundIrdNumberCommand
        {
            FundId = fund.Id,
            IrdNumber = RichSeedFundTaxPlan.FundIrdNumber,
            RowVersion = await RichSeedManagedFund.RowVersionAsync(
                services,
                db => db.FundTaxSettings.Where(row => db.ManagedFunds.Any(own => own.Id == row.ManagedFundId && own.PublicId == fund.Id)).Select(row => row.RowVersion),
                cancellationToken)
        }, cancellationToken);

        foreach (var investor in RichSeedFundTaxPlan.Investors)
        {
            var profile = investor.Customer.TaxProfile!;
            await actor.SendAsync(directory[investor.Customer.AdviserEmail], new SetCustomerTaxProfileCommand
            {
                Path = directory[investor.Customer.Email],
                TaxResidency = profile.Residency.ToString(),
                IrdNumberHeld = profile.IrdNumberHeld,
                RwtRatePercent = profile.RwtRatePercent
            }, cancellationToken);
            await WriteAsync(investor.Customer, investor.IrdNumber, RichSeedFundTaxPlan.NoticesOf(investor, start, window.RunDay));
        }

        // R10: the Customer to sign in as, who has a tax profile of rich-demo-seed R13.
        await WriteAsync(
            people.Customers.Single(customer => customer.Email == RichSeedFundTaxPlan.SignInEmail), RichSeedFundTaxPlan.CustomerIrdNumbers[0],
            [new PlannedRateNotice(PrescribedInvestorRates.Mid, RichSeedFundTaxPlan.FirstNoticeDay(start))]);

        async Task WriteAsync(PlannedCustomer customer, string? irdNumber, IReadOnlyList<PlannedRateNotice> notices)
        {
            var (adviser, id) = (directory[customer.AdviserEmail], directory[customer.Email]);
            if (irdNumber is not null)
            {
                await actor.SendAsync(adviser, new StoreCustomerIrdNumberCommand { Path = id, IrdNumber = irdNumber }, cancellationToken);
            }

            foreach (var notice in notices)
            {
                await actor.SendAsync(
                    adviser, new RecordInvestorRateNoticeCommand { Path = id, RatePercent = notice.RatePercent, NotifiedOn = notice.NotifiedOn },
                    cancellationToken);
            }
        }
    }
}
