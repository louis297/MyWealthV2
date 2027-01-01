using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Limits;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Application.Reports.Commands.RequestReport;
using MyWealthV2.Application.Users.Commands.CreateCustomer;
using MyWealthV2.Domain.Enums;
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

    /// <summary>R17 to R21, with the work in progress of rich-demo-seed R43: what people record after the runs. The applied quarter, the
    /// measured breaches and the figures of a quarter end that it reads are there on every run day.</summary>
    public static async Task AfterTheRunsAsync(
        IServiceProvider services, SeedWindow window, RichSeedManagedFund.SeededFund fund, RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var start = RichSeedManagedFund.StartDay(window.RunDay);
        var firstQuarterEnd = FundTaxRules.QuarterOf(start).To;
        await actor.SendAsync(tenantAdmin, FundUpdateSettingsOf(fund.Id, start), cancellationToken);

        var past = await PastAsync(services, fund.Id, cancellationToken);
        await actor.SendAsync(
            tenantAdmin,
            new MakeInlandRevenueFileCommand { FundId = fund.Id, Kind = nameof(InlandRevenueFileKind.PeriodicReturn), FundTaxQuarterId = past.AppliedQuarterId },
            cancellationToken);
        await BreachesAsync(actor, tenantAdmin, fund.Id, past, firstQuarterEnd, cancellationToken);
        var error = await PricingErrorAsync(services, window.RunDay, fund.Id, past, directory, cancellationToken);

        var quarters = await actor.SendAsync(tenantAdmin, new GetFundUpdateQuartersQuery(fund.Id), cancellationToken);
        await AskAsync(DemoCatalog.FundUpdateReportCode, new { managedFundId = fund.Id, quarterEnd = quarters.Items.Where(row => row.Ready).Max(row => row.QuarterEnd) });
        await AskAsync(DemoCatalog.LimitBreachReportCode, new { managedFundId = fund.Id, quarterEnd = firstQuarterEnd });
        await AskAsync(DemoCatalog.FundTaxReturnReportCode, new { managedFundId = fund.Id, taxYear = past.AppliedTaxYear });
        await AskAsync(DemoCatalog.PricingErrorReportCode, new { pricingErrorId = error });

        async Task AskAsync(string code, object parameters) =>
            await actor.SendAsync(tenantAdmin, new RequestReportCommand
            {
                ReportId = await ReportAsync(services, code, cancellationToken), Parameters = JsonSerializer.SerializeToElement(parameters)
            }, cancellationToken);
    }

    /// <summary>What the runs stored that the steps after them name.</summary>
    private sealed record Past(
        Guid AppliedQuarterId, int AppliedTaxYear, Guid CashBreachId, DateOnly CashBreachFirstDay, DateOnly PricedDay, decimal PricedNetAssetValue);

    private static async Task<Past> PastAsync(IServiceProvider services, Guid fundId, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == fundId, cancellationToken);
        var quarter = await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Status == FundTaxQuarterStatus.Applied)
            .OrderByDescending(row => row.To).FirstAsync(cancellationToken);
        var breach = await db.FundLimitBreaches.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Source == LimitBreachSource.Measured && row.Category == AssetCategory.CashAndCashEquivalents)
            .OrderBy(row => row.FirstDay).FirstAsync(cancellationToken);

        // R20: a day that was dealt at least a week ago, and not the day a quarter was applied on, when units were cancelled at its price.
        var latest = fund.DealtThrough!.Value.AddDays(-7);
        var price = await db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Status == UnitPriceStatus.Published && row.Basis == UnitPriceBasis.NetAssetValue
                          && row.Date <= latest
                          && !db.FundTaxQuarters.IgnoreQueryFilters().Any(own => own.ManagedFundId == fund.Id && own.AppliedDay == row.Date))
            .OrderByDescending(row => row.Date).FirstAsync(cancellationToken);
        return new Past(quarter.PublicId, quarter.TaxYear, breach.PublicId, breach.FirstDay, price.Date, price.PricedNetAssetValue);
    }

    /// <summary>R17.</summary>
    private static WriteFundUpdateSettingsCommand FundUpdateSettingsOf(Guid fundId, DateOnly start) => new()
    {
        FundId = fundId,
        SchemeName = "Example Managed Investment Scheme",
        Description = Sample("an invented fund. It aims for growth over the long term from shares in New Zealand and the United States, with some cash."),
        RiskProfileUrl = "https://example.com/risk-profile",
        OfferRegisterUrl = "https://example.com/offer-register",
        CurrencyHedging = Sample("the fund does not hedge its foreign currency."),
        Notes = Sample("every text of this document is invented."),
        KeyPersonnel =
        [
            new FundKeyPersonBody(
                "Example Person One", "Portfolio manager", start.AddDays(-400), new FundOtherPositionBody("Analyst", "Example Research Limited", 36, false)),
            new FundKeyPersonBody("Example Person Two", "Chief investment officer", start.AddDays(-900), null)
        ],
        PreparedUnderActStated = false
    };

    /// <summary>R19: the one assessment of a measured breach, and the one breach that a person records.</summary>
    private static async Task BreachesAsync(
        IRichSeedActor actor, Guid tenantAdmin, Guid fundId, Past past, DateOnly firstQuarterEnd, CancellationToken cancellationToken)
    {
        await actor.SendAsync(tenantAdmin, new AssessFundLimitBreachCommand
        {
            FundId = fundId,
            BreachId = past.CashBreachId,
            Outcome = nameof(LimitBreachOutcome.NotMaterial),
            AwareOn = past.CashBreachFirstDay,
            Cause = Sample("the fund held its first money as cash while it bought its first investments."),
            Reason = Sample("an invented reason.")
        }, cancellationToken);

        var recorded = await actor.SendAsync(tenantAdmin, new RecordFundLimitBreachCommand
        {
            FundId = fundId,
            Group = nameof(FundLimitGroup.InvestmentPolicy),
            Title = "Example: more than 10% of the fund in one issuer",
            Description = Sample("an invented breach of a limit that the platform does not measure."),
            FirstDay = firstQuarterEnd
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new AssessFundLimitBreachCommand
        {
            FundId = fundId,
            BreachId = recorded,
            Outcome = nameof(LimitBreachOutcome.Material),
            AwareOn = firstQuarterEnd.AddDays(2),
            ReportedOn = firstQuarterEnd.AddDays(7),
            Cause = Sample("an invented cause."),
            Reason = Sample("an invented reason."),
            CorrectionSteps = Sample("an invented step to end the breach."),
            PreventionSteps = Sample("an invented step to prevent it."),
            Timeframe = Sample("an invented timeframe.")
        }, cancellationToken);
    }

    /// <summary>R20: recorded, followed up and proposed by one person, and approved by a second one. The next daily run applies it.</summary>
    private static async Task<Guid> PricingErrorAsync(
        IServiceProvider services, DateOnly runDay, Guid fundId, Past past, RichSeedPeopleDirectory directory, CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var error = await actor.SendAsync(tenantAdmin, new RecordPricingErrorCommand
        {
            FundId = fundId,
            Cause = Sample("an invented error. The price of one holding was entered 1% too low."),
            FoundOn = runDay,
            NoticeText = Sample("an invented notice."),
            Days = [new PricingErrorDayBody(past.PricedDay, Math.Round(past.PricedNetAssetValue * 1.01m, 2, MidpointRounding.AwayFromZero))]
        }, cancellationToken);
        Task<string> CurrentAsync() => RichSeedManagedFund.RowVersionAsync(
            services, db => db.PricingErrors.Where(row => row.PublicId == error).Select(row => row.RowVersion), cancellationToken);

        await actor.SendAsync(tenantAdmin, new WritePricingErrorFollowUpCommand
        {
            FundId = fundId, ErrorId = error, RowVersion = await CurrentAsync(), CorrectedOn = runDay, PreventionSteps = Sample("an invented step.")
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new ProposePricingErrorCommand
        {
            FundId = fundId, ErrorId = error, RowVersion = await CurrentAsync(), Outcome = nameof(PricingErrorOutcome.Material), Reason = Sample("an invented reason.")
        }, cancellationToken);
        await actor.SendAsync(
            directory[DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail],
            new ApprovePricingErrorCommand { FundId = fundId, ErrorId = error, RowVersion = await CurrentAsync() }, cancellationToken);
        return error;
    }

    private static async Task<Guid> ReportAsync(IServiceProvider services, string code, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Reports.AsNoTracking().Where(row => row.Code == code).Select(row => row.PublicId).SingleAsync(cancellationToken);
    }

    /// <summary>R28: every text of the seed says that it is invented.</summary>
    private static string Sample(string text) => $"Sample data: {text}";
}
