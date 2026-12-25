using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The state the tests of a unit need and no route makes (docs/features/fund-units.md §10).</summary>
internal static class FundUnitDb
{
    /// <summary>A fund of the Tenant with its unit, written straight to the database. The symbol is not checked: a unit may
    /// have the suffix of a connection that was configured after it was set up.</summary>
    public static async Task<Instrument> InsertAsync(int tenantId, string symbol = "NBF", string currency = "USD")
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fund = ManagedFund.Open(
            tenantId, $"{symbol} Fund", await db.Set<Currency>().SingleAsync(row => row.Code == currency), today, null, null, today);
        fund.CreatedBy = "test";
        db.ManagedFunds.Add(fund);
        await db.SaveChangesAsync();
        fund.SetUpUnit(1m, UnitPricingTerms.Starting.PriceDecimals);
        var unit = Instrument.CreateUnit(fund, symbol, TaxYear.Of(DateTimeOffset.UtcNow));
        var settings = UnitPricingSettings.First(fund, UnitPricingTerms.Starting);
        unit.CreatedBy = settings.CreatedBy = "test";
        foreach (var treatment in unit.FifTreatments)
        {
            treatment.CreatedBy = "test";
        }

        db.Instruments.Add(unit);
        db.UnitPricingSettings.Add(settings);
        await db.SaveChangesAsync();
        return unit;
    }
}
