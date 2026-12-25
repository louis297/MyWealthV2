using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Corporate actions that are effective in the past, each with the entitlement of one account, written straight to
/// the database: no route enters an ex-date that far back.</summary>
internal static class FundDividends
{
    /// <summary>A dividend entered by hand, of 2,000 shares at 0.72 with 15 % foreign tax unless told otherwise, so 1,224.00 to
    /// come. Answers the id of the entitlement.</summary>
    public static Task<long> InsertAsync(
        Guid accountId, Guid instrumentId, DateOnly exDate, DateTimeOffset effectiveAt, decimal gross = 1_440.00m,
        decimal foreignTax = 216.00m, EntitlementReason? notApplied = null) =>
        InsertAsync(
            accountId, instrumentId, effectiveAt,
            (tenantId, instrument) => CorporateAction.EnterDividend(
                tenantId, instrument, DividendTerms.Create(0.72m, DividendTaxSource.Foreign, null, 15m, null), exDate, null, null, null),
            (tenantId, action, account) =>
            {
                var entitlement = CorporateActionEntitlement.CreateDividend(
                    tenantId, action, account, 2_000m, new DividendSourceAmounts(gross, 0m, foreignTax), false, null, effectiveAt);
                if (notApplied is { } reason)
                {
                    entitlement.MarkNotApplied(reason, effectiveAt);
                }

                return entitlement;
            });

    public static async Task<long> InsertAsync(
        Guid accountId, Guid instrumentId, DateTimeOffset effectiveAt, Func<int, int, CorporateAction> enter,
        Func<int, int, int, CorporateActionEntitlement> entitle)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var instrument = await db.Instruments.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == instrumentId);
        var action = enter(account.TenantId, instrument.Id);
        action.CreatedBy = "test";
        action.MakeEffective(effectiveAt);
        db.CorporateActions.Add(action);
        await db.SaveChangesAsync();
        var entitlement = entitle(account.TenantId, action.Id, account.Id);
        db.CorporateActionEntitlements.Add(entitlement);
        await db.SaveChangesAsync();
        return entitlement.Id;
    }
}
