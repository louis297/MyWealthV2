using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Broker;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// What the checks before the first write found (rich-seed-outside-development R3): every failed check, and the password
/// of R2 when it passed.
/// </summary>
public sealed record RichSeedCheckResult(IReadOnlyList<string> Problems, string? Password)
{
    public bool Passed => Problems.Count == 0 && Password is not null;

    public override string ToString() => $"RichSeedCheckResult {{ Problems = {Problems.Count} }}";
}

/// <summary>
/// Rich-seed-outside-development R3: what the platform side checks before its first write. It reads only, and reports
/// every failed check of the run, not only the first.
/// </summary>
public static class RichSeedChecks
{
    /// <summary>Check 5: the currencies of the demo catalog other than USD, each needing a rate to and from USD.</summary>
    public static IReadOnlyList<string> RateCurrencies { get; } = ["NZD", "AUD", "EUR", "GBP", "JPY"];

    private const string Usd = "USD";

    public static async Task<RichSeedCheckResult> RunAsync(
        IServiceProvider services, bool isDevelopment, RichSeedSettings settings, DateOnly runDay, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var problems = new List<string>();

        // 1. The password of R2.
        var password = await RichSeedPassword.ResolveAsync(
            settings.Password, isDevelopment, scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
        if (password.Problem is { } passwordProblem)
        {
            problems.Add(passwordProblem);
        }

        // 2. The valuation, interest and advisory fee runs are started as an Active SystemAdmin (R10).
        if (!await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(person => person.Role == UserRole.SystemAdmin && person.Status == UserStatus.Active, cancellationToken))
        {
            problems.Add("there is no Active SystemAdmin to start the valuation, interest and advisory fee runs.");
        }

        // 3, 4. Tenant demo, or the broker connection the demo seed gives the tenant it creates.
        var demo = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.Code == DemoCatalog.TenantCode, cancellationToken);
        if (demo is null)
        {
            if (scope.ServiceProvider.GetService<IBrokerConnections>()?.IsConfigured(DemoTenantSeed.BrokerConnection) != true)
            {
                problems.Add(
                    $"tenant {DemoCatalog.TenantCode} does not exist and webapi has no broker connection named {DemoTenantSeed.BrokerConnection} to give it.");
            }
        }
        else
        {
            if (!demo.IsActive)
            {
                problems.Add($"tenant {DemoCatalog.TenantCode} is disabled.");
            }

            if (string.IsNullOrEmpty(demo.BrokerConnection))
            {
                problems.Add($"tenant {DemoCatalog.TenantCode} has no broker connection; the seed places orders.");
            }

            if (demo.ClosedThrough is { } closedThrough)
            {
                problems.Add(FormattableString.Invariant(
                    $"tenant {DemoCatalog.TenantCode} is closed through {closedThrough:yyyy-MM-dd}; the seed writes backdated entries into the open period only."));
            }

            problems.AddRange(await FundInstrumentProblemsAsync(db, demo.Id, runDay, cancellationToken));
        }

        // 5. The conversions and every valuation need a rate to and from USD, stored before the run day.
        var pairs = await db.FxRates.AsNoTracking()
            .Where(row => row.AsOfDate < runDay
                && ((row.BaseCurrency == Usd && RateCurrencies.Contains(row.QuoteCurrency))
                    || (row.QuoteCurrency == Usd && RateCurrencies.Contains(row.BaseCurrency))))
            .Select(row => new { row.BaseCurrency, row.QuoteCurrency })
            .Distinct()
            .ToListAsync(cancellationToken);
        var stored = pairs.Select(pair => (pair.BaseCurrency.Trim(), pair.QuoteCurrency.Trim())).ToHashSet();
        var before = runDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var currency in RateCurrencies)
        {
            foreach (var (from, to) in new[] { (Usd, currency), (currency, Usd) })
            {
                if (!stored.Contains((from, to)))
                {
                    problems.Add($"no rate from {from} to {to} is stored before {before}; run the FX jobs first.");
                }
            }
        }

        return new RichSeedCheckResult(problems, password.Password);
    }

    /// <summary>Check 6 (rich-seed-fund-tax R2): the Instruments that the managed fund may hold, where they exist, have a FIF treatment
    /// that the income of a fund is worked out under, for each tax year of its past. With another one no fund tax quarter is applied, and
    /// the steps after the runs fail half-way.</summary>
    private static async Task<IReadOnlyList<string>> FundInstrumentProblemsAsync(
        ApplicationDbContext db, int tenantId, DateOnly runDay, CancellationToken cancellationToken)
    {
        var symbols = RichSeedManagedFund.InstrumentSymbols;
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking().Include(row => row.FifTreatments)
            .Where(row => row.TenantId == tenantId && symbols.Contains(row.Symbol))
            .OrderBy(row => row.Symbol)
            .ToListAsync(cancellationToken);
        var taxYears = new[] { TaxYear.OfDay(runDay.AddDays(-RichSeedManagedFund.PastDays)), TaxYear.OfDay(runDay) }.Distinct();
        return
        [
            .. from instrument in instruments
               from taxYear in taxYears
               let treatment = instrument.FifTreatmentFor(taxYear)
               where treatment is not (FifTreatment.NotForeign or FifTreatment.ExemptAsxListed or FifTreatment.Attributing)
               select FormattableString.Invariant(
                   $"instrument {instrument.Symbol} of tenant {DemoCatalog.TenantCode} has the FIF treatment {treatment} for tax year {taxYear}; the income of the managed fund of the seed needs NotForeign, ExemptAsxListed or Attributing.")
        ];
    }
}
